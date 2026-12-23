using AutoFixture;
using AutoMapper;
using FluentAssertions;
using FrontendSchemeRegistration.Application.DTOs;
using FrontendSchemeRegistration.Application.DTOs.Prns;
using FrontendSchemeRegistration.Application.Options;
using FrontendSchemeRegistration.Application.Services.Interfaces;
using FrontendSchemeRegistration.UI.Services;
using FrontendSchemeRegistration.UI.ViewModels.Prns;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;

namespace FrontendSchemeRegistration.UI.UnitTests.Services;

using Microsoft.Extensions.Time.Testing;

[TestFixture]
public class PrnServiceTests
{
    private Mock<IWebApiGatewayClient> _webApiGatewayClientMock;
    private PrnService _systemUnderTest;
    private static readonly Fixture Fixture = new();
    private Mock<ILogger<PrnService>> _loggerMock;
    private FakeTimeProvider _fakeTimeProvider;
    private Mock<IMapper> _mapperMock;

    [SetUp]
    public void SetUp()
    {
        _webApiGatewayClientMock = new Mock<IWebApiGatewayClient>();
        _loggerMock = new Mock<ILogger<PrnService>>();
        _fakeTimeProvider = new FakeTimeProvider();
        _mapperMock = new Mock<IMapper>();

        _mapperMock.Setup(m => m.Map<List<PrnSearchResultViewModel>>(It.IsAny<object>()))
            .Returns<object>(source =>
            {
                if (source == null) return new List<PrnSearchResultViewModel>();
                if (source is not List<PrnModel> models) return new List<PrnSearchResultViewModel>();
                return models.Select(p => new PrnSearchResultViewModel()).ToList();
            });

        var globalVariables = Options.Create(new GlobalVariables { LogPrefix = "[FrontendSchemaRegistration]" });

        _systemUnderTest = new PrnService(_webApiGatewayClientMock.Object, _fakeTimeProvider, _mapperMock.Object, globalVariables, _loggerMock.Object);
    }

    [Test]
    public async Task GetPrnSearchResultsAsync_ReturnsMatchingPrns()
    {
        SearchPrnsViewModel request = new SearchPrnsViewModel { PageSize = 5, Search = "search me" };
        var pageOne = new List<PrnModel>();
        for (int i = 0; i < request.PageSize; i++)
        {
            pageOne.Add(Fixture.Create<PrnModel>());
        }
        var pageTwo = new List<PrnModel> { Fixture.Create<PrnModel>() };
        PaginatedResponse<PrnModel> paginatedResposne = new PaginatedResponse<PrnModel>();

        paginatedResposne.SearchTerm = request.Search;
        paginatedResposne.Items = pageTwo;
        paginatedResposne.CurrentPage = 2;
        paginatedResposne.TotalItems = pageTwo.Count + pageOne.Count;
        paginatedResposne.PageSize = request.PageSize;
        paginatedResposne.TypeAhead = new List<string> { "prn number", "issued by" };

        _webApiGatewayClientMock.Setup(x => x.GetSearchPrnsAsync(It.IsAny<PaginatedRequest>())).ReturnsAsync(paginatedResposne);

        // Act
        var prnSearchResults = await _systemUnderTest.GetPrnSearchResultsAsync(request);

        // Assert
        prnSearchResults.SearchString.Should().Be(request.Search);
        prnSearchResults.ActivePageOfResults.Count.Should().Be(pageTwo.Count);
        prnSearchResults.PagingDetail.CurrentPage.Should().Be(paginatedResposne.CurrentPage);
        prnSearchResults.PagingDetail.PageSize.Should().Be(request.PageSize);
        prnSearchResults.PagingDetail.TotalItems.Should().Be(paginatedResposne.TotalItems);
        prnSearchResults.TypeAhead.Should().BeEquivalentTo(paginatedResposne.TypeAhead);
        prnSearchResults.ComplianceYear.Should().BeGreaterThan(0); // Verify ComplianceYear is set
    }
}
