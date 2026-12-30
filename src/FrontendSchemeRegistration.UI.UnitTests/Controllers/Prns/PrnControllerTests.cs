namespace FrontendSchemeRegistration.UI.UnitTests.Controllers.Prns
{
    using AutoFixture;
    using EPR.Common.Authorization.Models;
    using EPR.Common.Authorization.Sessions;
    using FluentAssertions;
    using FrontendSchemeRegistration.Application.Constants;
    using FrontendSchemeRegistration.Application.DTOs.ComplianceScheme;
    using FrontendSchemeRegistration.Application.Options;
    using FrontendSchemeRegistration.UI.Constants;
    using FrontendSchemeRegistration.UI.Controllers.Prns;
    using FrontendSchemeRegistration.UI.Extensions;
    using FrontendSchemeRegistration.UI.Services.Interfaces;
    using FrontendSchemeRegistration.UI.Sessions;
    using FrontendSchemeRegistration.UI.ViewModels;
    using FrontendSchemeRegistration.UI.ViewModels.Prns;
    using Microsoft.AspNetCore.Http;
    using Microsoft.AspNetCore.Mvc;
    using Microsoft.AspNetCore.Mvc.Controllers;
    using Microsoft.AspNetCore.Mvc.Routing;
    using Microsoft.AspNetCore.Mvc.ViewFeatures;
    using Microsoft.AspNetCore.Routing;
    using Microsoft.Extensions.Options;
    using Moq;
    using NUnit.Framework;
    using System.Text;
    using System.Threading.Tasks;

    [TestFixture]
    public class PrnControllerTests
    {
        private Mock<IPrnService> _prnServiceMock;
        private Mock<IUrlHelper> _urlHelperMock;
        private Mock<ISessionManager<FrontendSchemeRegistrationSession>> _sessionManagerMock;
        
        private Mock<Microsoft.FeatureManagement.IFeatureManager> _featureManagerMock;
        private Microsoft.Extensions.Time.Testing.FakeTimeProvider _timeProvider;
        private const string WasteObligationsBaseAddress = "https://waste-obligations";

        private PrnsController _controller;
        private static readonly IFixture _fixture = new Fixture();

        [SetUp]
        public void SetUp()
        {
            _prnServiceMock = new Mock<IPrnService>();
            _urlHelperMock = new Mock<IUrlHelper>();
            _urlHelperMock.Setup(url => url.Action(It.Is<UrlActionContext>(uac => uac.Action == "SearchPrns")))
                .Returns(PagePaths.Prns.Search);
            _sessionManagerMock = new Mock<ISessionManager<FrontendSchemeRegistrationSession>>();

            _featureManagerMock = new Mock<Microsoft.FeatureManagement.IFeatureManager>();
            _timeProvider = new Microsoft.Extensions.Time.Testing.FakeTimeProvider(new DateTimeOffset(2026, 10, 16, 0, 0, 0, TimeSpan.Zero));

            _controller = new PrnsController(_prnServiceMock.Object, _sessionManagerMock.Object, Options.Create(new CsocOptions { WasteObligationsBaseAddress = WasteObligationsBaseAddress }))
            {
                Url = _urlHelperMock.Object
            };

            _controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    Session = new Mock<ISession>().Object
                },
                RouteData = new RouteData(),
                ActionDescriptor = new ControllerActionDescriptor()
            };

            var tempData = new TempDataDictionary(Mock.Of<HttpContext>(), Mock.Of<ITempDataProvider>());
            _controller.TempData = tempData;
        }

        [Test]
        public async Task SearchPrns_OnFindingZeroPrns_ShouldReturnEmptyView()
        {
            // Arrange
            SearchPrnsViewModel request = new();
            PrnSearchResultListViewModel emptySearchResult = new();
            emptySearchResult.ActivePageOfResults = new();

            _prnServiceMock.Setup(x => x.GetPrnSearchResultsAsync(It.IsAny<SearchPrnsViewModel>())).ReturnsAsync(emptySearchResult);

            // Act
            var response = await _controller.SearchPrns(request);

            var view = response.Should().BeOfType<ViewResult>().Which;
            view.ViewName.Should().Be("SearchPrnsEmpty");
            _prnServiceMock.Verify(x => x.GetPrnSearchResultsAsync(It.IsAny<SearchPrnsViewModel>()), Times.Once);
        }

        [Test]
        public async Task SearchPrns_OnFindingZeroOfZeroPrns_ShouldReturnEmptyView()
        {
            // Arrange
            SearchPrnsViewModel request = new();
            request.FilterBy = "SomeFilter";
            PrnSearchResultListViewModel emptySearchResult = new();
            emptySearchResult.ActivePageOfResults = new();

            _prnServiceMock.Setup(x => x.GetPrnSearchResultsAsync(It.IsAny<SearchPrnsViewModel>())).ReturnsAsync(emptySearchResult);
            _prnServiceMock.Setup(x => x.GetPrnSearchResultsAsync(request)).ReturnsAsync(emptySearchResult);

            // Act
            var response = await _controller.SearchPrns(request);

            // Assert
            var view = response.Should().BeOfType<ViewResult>().Which;
            view.ViewName.Should().Be("SearchPrnsEmpty");
            _prnServiceMock.Verify(x => x.GetPrnSearchResultsAsync(It.IsAny<SearchPrnsViewModel>()), Times.Exactly(2));
        }

        [Test]
        public async Task SearchPrns_OnFindingZeroOfManyPrns_ShouldReturnView()
        {
            // Arrange
            SearchPrnsViewModel request = new();
            request.FilterBy = "SomeFilter";
            PrnSearchResultListViewModel emptySearchResult = new();
            emptySearchResult.ActivePageOfResults = new();
            var allSearchResult = _fixture.Create<PrnSearchResultListViewModel>();

            _prnServiceMock.Setup(x => x.GetPrnSearchResultsAsync(It.IsAny<SearchPrnsViewModel>())).ReturnsAsync(allSearchResult);
            _prnServiceMock.Setup(x => x.GetPrnSearchResultsAsync(request)).ReturnsAsync(emptySearchResult);

            // Act
            var response = await _controller.SearchPrns(request);

            // Assert
            var view = response.Should().BeOfType<ViewResult>().Which;
            view.ViewName.Should().BeNull();
            _prnServiceMock.Verify(x => x.GetPrnSearchResultsAsync(It.IsAny<SearchPrnsViewModel>()), Times.Exactly(2));
        }

        [Test]
        public async Task SearchPrns_WhenServiceReturnsNull_ReturnsViewWithNullModel()
        {
            // Arrange
            var request = _fixture.Create<SearchPrnsViewModel>();
            _prnServiceMock.Setup(x => x.GetPrnSearchResultsAsync(request)).ReturnsAsync((PrnSearchResultListViewModel)null);

            // Act
            var result = await _controller.SearchPrns(request);

            // Assert
            var view = result.Should().BeOfType<ViewResult>().Which;
            view.ViewName.Should().BeNull();
            view.Model.Should().BeNull();
        }

        [Test]
        public async Task SearchPrns_WhenAllResultsAreNull_ReturnsViewWithOriginalModel()
        {
            // Arrange
            var request = new SearchPrnsViewModel { FilterBy = "SomeFilter" };
            var emptySearchResult = new PrnSearchResultListViewModel { ActivePageOfResults = new() };
            _prnServiceMock.Setup(x => x.GetPrnSearchResultsAsync(request)).ReturnsAsync(emptySearchResult);
            // no setup for the default (unfiltered) request, so the second lookup resolves to null

            // Act
            var result = await _controller.SearchPrns(request);

            // Assert
            var view = result.Should().BeOfType<ViewResult>().Which;
            view.ViewName.Should().BeNull();
            view.Model.Should().Be(emptySearchResult);
        }

        [Test]
        public async Task SearchPrns_ShouldReturnViewWithCorrectModel_WhenPageIsValid()
        {
            // Arrange
            var request = _fixture.Create<SearchPrnsViewModel>();
            var prnSearchResult = _fixture.Create<PrnSearchResultListViewModel>();
            var testUrl = _fixture.Create<string>();

            request.Page = 3;
            prnSearchResult.PagingDetail = new PagingDetail { TotalPages = 5, PagingLink = string.Empty };
            _prnServiceMock.Setup(service => service.GetPrnSearchResultsAsync(request)).ReturnsAsync(prnSearchResult);
            _urlHelperMock.Setup(x => x.Action(It.IsAny<UrlActionContext>())).Returns(testUrl);
            // Act
            var result = await _controller.SearchPrns(request);
            // Assert
            var viewResult = result as ViewResult;
            viewResult.Should().NotBeNull();
            viewResult.Model.Should().Be(prnSearchResult);
            prnSearchResult.PagingDetail.PagingLink.Should().Contain(testUrl);
            _controller.ViewData.Should().NotContainKey("BackLinkToDisplay");
        }

        [Test]
        public async Task SearchPrns_ShowsNoBackLink()
        {
            var request = new SearchPrnsViewModel { FilterBy = "accepted-all" };
            var prnSearchResult = _fixture.Create<PrnSearchResultListViewModel>();
            prnSearchResult.PagingDetail = new PagingDetail { TotalPages = 2, PagingLink = string.Empty };
            _prnServiceMock.Setup(service => service.GetPrnSearchResultsAsync(request)).ReturnsAsync(prnSearchResult);
            _urlHelperMock.Setup(x => x.Content($"~/{PagePaths.Prns.ObligationsHome}")).Returns("/report-data/manage-your-recycling-obligations");

            var result = await _controller.SearchPrns(request);

            result.Should().BeOfType<ViewResult>();
            ((string?)_controller.ViewBag.BackLinkToDisplay).Should().BeNullOrEmpty();
            prnSearchResult.PagingDetail.PagingLink.Should().NotContain("returnUrl");
        }

        [Test]
        public async Task SearchPrns_WithNoPrns_ShowsNoBackLink()
        {
            _prnServiceMock.Setup(x => x.GetPrnSearchResultsAsync(It.IsAny<SearchPrnsViewModel>()))
                .ReturnsAsync(new PrnSearchResultListViewModel { ActivePageOfResults = [] });
            _urlHelperMock.Setup(x => x.Content($"~/{PagePaths.Prns.ObligationsHome}")).Returns("/report-data/manage-your-recycling-obligations");

            var response = await _controller.SearchPrns(new SearchPrnsViewModel());

            response.Should().BeOfType<ViewResult>().Which.ViewName.Should().Be("SearchPrnsEmpty");
            ((string?)_controller.ViewBag.BackLinkToDisplay).Should().BeNullOrEmpty();
        }

        [Test]
        [TestCase(null, "enter_prn_or_pern_number")]
        [TestCase("", "enter_prn_or_pern_number")]
        [TestCase(" ", "enter_prn_or_pern_number")]
        public async Task SearchPrns_WhenButtonIsClicked_AndSearchIsEmpty_AddErrorsIntoModelState(string search, string expectedError)
        {
            var emptySearchResult = new PrnSearchResultListViewModel();
            emptySearchResult.ActivePageOfResults = new();

            var buttonRequest = new SearchPrnsViewModel
            {
                Source = "button",
                Search = search
            };

            // though the button search returns zero matches, ensure there are some results available
            var allSearchResult = _fixture.Create<PrnSearchResultListViewModel>();

            _prnServiceMock.Setup(x => x.GetPrnSearchResultsAsync(It.IsAny<SearchPrnsViewModel>())).ReturnsAsync(allSearchResult);
            _prnServiceMock.Setup(x => x.GetPrnSearchResultsAsync(buttonRequest)).ReturnsAsync(emptySearchResult);

            // Act
            var result = await _controller.SearchPrns(buttonRequest);

            // Assert
            var view = result.Should().BeOfType<ViewResult>().Which;
            view.ViewData.ModelState.Count.Should().Be(1);
            view.ViewData.ModelState.GetModelStateEntry("search").Value.Errors.Select(x => x.ErrorMessage)
                .Should().Contain(expectedError);
        }

        [Test]
        [TestCase(null)]
        [TestCase("")]
        [TestCase(" ")]
        public async Task SearchPrns_WhenSearchIsEmpty_ReturnsView_WithQueryString(string search)
        {
	        // Arrange
	        var searchResults = new PrnSearchResultListViewModel
	        {
		        ActivePageOfResults = new List<PrnSearchResultViewModel>()
	        };
	        var buttonRequest = new SearchPrnsViewModel
	        {
		        Source = "button",
		        Search = search
	        };

            // though the button search returns zero matches, ensure there are some results available
            var allSearchResult = _fixture.Create<PrnSearchResultListViewModel>();

            _prnServiceMock.Setup(x => x.GetPrnSearchResultsAsync(It.IsAny<SearchPrnsViewModel>())).ReturnsAsync(allSearchResult);
            _prnServiceMock.Setup(x => x.GetPrnSearchResultsAsync(buttonRequest)).ReturnsAsync(searchResults);

            // Act
            var result = await _controller.SearchPrns(buttonRequest);
	        // Assert
	        _prnServiceMock.Verify(x => x.GetPrnSearchResultsAsync(It.IsAny<SearchPrnsViewModel>()), Times.Exactly(2));
	        var view = result.Should().BeOfType<ViewResult>().Which;
	        view.Model.Should().BeEquivalentTo(searchResults);
            view.ViewData.ModelState["search"].Errors[0].ErrorMessage.Should().Be("enter_prn_or_pern_number");

	        var model = view.Model as PrnSearchResultListViewModel;
	        model.PagingDetail.PagingLink.Should().Be(string.Concat(PagePaths.Prns.Search, $"?search={search}&sortBy={buttonRequest.SortBy}&filterBy={buttonRequest.FilterBy}&page="));
        }

        [Test]
        public async Task SearchPrns_WhenSearchReturnsMatches_ReturnsView_WithQueryString()
        {
	        // Arrange
	        var request = _fixture.Create<SearchPrnsViewModel>();
	        request.Source = "button";
	        var searchResults = _fixture.Create<PrnSearchResultListViewModel>();
	        searchResults.ActivePageOfResults = new List<PrnSearchResultViewModel> { new PrnSearchResultViewModel() }; // Ensure there are matches
	        _prnServiceMock.Setup(x => x.GetPrnSearchResultsAsync(It.IsAny<SearchPrnsViewModel>())).ReturnsAsync(searchResults);
	        var urlHelperMock = new Mock<IUrlHelper>();
	        urlHelperMock.Setup(x => x.Action(It.IsAny<UrlActionContext>())).Returns("/expected-url");
	        _controller.Url = urlHelperMock.Object;
	        // Act
	        var result = await _controller.SearchPrns(request);
	        // Assert
	        _prnServiceMock.Verify(x => x.GetPrnSearchResultsAsync(It.IsAny<SearchPrnsViewModel>()), Times.Once);
	        var view = result.Should().BeOfType<ViewResult>().Which;
	        view.Model.Should().BeEquivalentTo(searchResults);
	        view.ViewData.ModelState.Count.Should().Be(0);
	        var model = view.Model as PrnSearchResultListViewModel;
	        var expectedQueryString = $"?search={request.Search}&sortBy={request.SortBy}&filterBy={request.FilterBy}&page=";
	        model.PagingDetail.PagingLink.Should().Be("/expected-url" + expectedQueryString);
            _controller.ViewData.Should().NotContainKey("BackLinkToDisplay");
        }

        private static PrnSearchResultListViewModel SearchResultsWithEachStatus(int complianceYear) => new()
        {
            ComplianceYear = complianceYear,
            ActivePageOfResults =
            [
                new PrnSearchResultViewModel { ExternalId = Guid.NewGuid(), ApprovalStatus = PrnStatus.AwaitingAcceptance },
                new PrnSearchResultViewModel { ExternalId = Guid.NewGuid(), ApprovalStatus = PrnStatus.Accepted },
                new PrnSearchResultViewModel { ExternalId = Guid.NewGuid(), ApprovalStatus = PrnStatus.Rejected },
                new PrnSearchResultViewModel { ExternalId = Guid.NewGuid(), ApprovalStatus = PrnStatus.Cancelled }
            ]
        };

        private void GivenSignedInAs(Organisation organisation, RegistrationSession registrationSession = null, int? selectedObligationYear = null)
        {
            var userData = new UserData { Organisations = [organisation] };
            _controller.ControllerContext.HttpContext.User = new System.Security.Claims.ClaimsPrincipal(
                new System.Security.Claims.ClaimsIdentity(
                [
                    new System.Security.Claims.Claim(
                        System.Security.Claims.ClaimTypes.UserData,
                        System.Text.Json.JsonSerializer.Serialize(userData))
                ]));
            _sessionManagerMock.Setup(m => m.GetSessionAsync(It.IsAny<ISession>())).ReturnsAsync(
                new FrontendSchemeRegistrationSession
                {
                    RegistrationSession = registrationSession ?? new RegistrationSession(),
                    PrnSession = new PrnSession { SelectedObligationYear = selectedObligationYear }
                });
        }

        [Test]
        public async Task SearchPrns_LinksEveryNoteToEprNextGenForTheYear()
        {
            var organisationId = Guid.NewGuid();
            GivenSignedInAs(new Organisation { Id = organisationId, OrganisationRole = OrganisationRoles.Producer });
            var results = SearchResultsWithEachStatus(2026);
            _prnServiceMock.Setup(x => x.GetPrnSearchResultsAsync(It.IsAny<SearchPrnsViewModel>())).ReturnsAsync(results);

            var response = await _controller.SearchPrns(new SearchPrnsViewModel());

            var model = response.Should().BeOfType<ViewResult>().Which.Model.Should().BeOfType<PrnSearchResultListViewModel>().Which;
            var prns = model.ActivePageOfResults;
            prns[0].PrnHref.Should().Be($"{WasteObligationsBaseAddress}/producer/{organisationId}/prns/{prns[0].ExternalId}?year=2026&from=search&lang=en");
            prns[1].PrnHref.Should().Be($"{WasteObligationsBaseAddress}/producer/{organisationId}/prns/{prns[1].ExternalId}?year=2026&from=search&lang=en");
            prns[2].PrnHref.Should().Be($"{WasteObligationsBaseAddress}/producer/{organisationId}/prns/{prns[2].ExternalId}?year=2026&from=search&lang=en");
            prns[3].PrnHref.Should().Be($"{WasteObligationsBaseAddress}/producer/{organisationId}/prns/{prns[3].ExternalId}?year=2026&from=search&lang=en");
        }

        [Test]
        public async Task SearchPrns_ForAComplianceScheme_LinksToTheSelectedScheme()
        {
            var schemeId = Guid.NewGuid();
            GivenSignedInAs(
                new Organisation { Id = Guid.NewGuid(), OrganisationRole = OrganisationRoles.ComplianceScheme },
                new RegistrationSession { SelectedComplianceScheme = new ComplianceSchemeDto { Id = schemeId } });
            var results = SearchResultsWithEachStatus(2025);
            _prnServiceMock.Setup(x => x.GetPrnSearchResultsAsync(It.IsAny<SearchPrnsViewModel>())).ReturnsAsync(results);

            var response = await _controller.SearchPrns(new SearchPrnsViewModel());

            var prns = response.Should().BeOfType<ViewResult>().Which.Model.Should().BeOfType<PrnSearchResultListViewModel>().Which.ActivePageOfResults;
            prns[0].PrnHref.Should().Be($"{WasteObligationsBaseAddress}/cso/{schemeId}/prns/{prns[0].ExternalId}?year=2025&from=search&lang=en");
        }
        [Test]
        public async Task SearchPrns_WhenAYearWasChosen_LinksToTheChosenYearNotTheCurrentOne()
        {
            var organisationId = Guid.NewGuid();
            GivenSignedInAs(new Organisation { Id = organisationId, OrganisationRole = OrganisationRoles.Producer }, selectedObligationYear: 2025);
            _prnServiceMock.Setup(x => x.GetPrnSearchResultsAsync(It.IsAny<SearchPrnsViewModel>())).ReturnsAsync(SearchResultsWithEachStatus(2026));

            var response = await _controller.SearchPrns(new SearchPrnsViewModel());

            var prns = response.Should().BeOfType<ViewResult>().Which.Model.Should().BeOfType<PrnSearchResultListViewModel>().Which.ActivePageOfResults;
            prns[0].PrnHref.Should().Be($"{WasteObligationsBaseAddress}/producer/{organisationId}/prns/{prns[0].ExternalId}?year=2025&from=search&lang=en");
        }

        [Test]
        public async Task SearchPrns_WhenTheUserHasNoUserData_KeepsThePackagingLinks()
        {
            _prnServiceMock.Setup(x => x.GetPrnSearchResultsAsync(It.IsAny<SearchPrnsViewModel>())).ReturnsAsync(SearchResultsWithEachStatus(2026));

            var response = await _controller.SearchPrns(new SearchPrnsViewModel());

            response.Should().BeOfType<ViewResult>().Which.Model.Should().BeOfType<PrnSearchResultListViewModel>()
                .Which.ActivePageOfResults.Should().OnlyContain(prn => prn.PrnHref == null);
        }
    }
}
