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
        private Mock<IDownloadPrnService> _mockDownloadPrnService;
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
            _mockDownloadPrnService = new Mock<IDownloadPrnService>();
            _urlHelperMock = new Mock<IUrlHelper>();
            _urlHelperMock.Setup(url => url.Action(It.Is<UrlActionContext>(uac => uac.Action == "SearchPrns")))
                .Returns(PagePaths.Prns.Search);
            _sessionManagerMock = new Mock<ISessionManager<FrontendSchemeRegistrationSession>>();

            _featureManagerMock = new Mock<Microsoft.FeatureManagement.IFeatureManager>();
            _timeProvider = new Microsoft.Extensions.Time.Testing.FakeTimeProvider(new DateTimeOffset(2026, 10, 16, 0, 0, 0, TimeSpan.Zero));

            _controller = new PrnsController(_prnServiceMock.Object, _sessionManagerMock.Object, _mockDownloadPrnService.Object, _featureManagerMock.Object, _timeProvider,
                Options.Create(new CsocOptions { WasteObligationsBaseAddress = WasteObligationsBaseAddress }))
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
            _controller.ViewData.Should().ContainKey("BackLinkToDisplay");
        }

        [Test]
        public async Task SearchPrns_WithAnAllowedReturnUrl_LinksBackToItAndKeepsItWhenPaging()
        {
            const string returnUrl = WasteObligationsBaseAddress + "/producer/abc/obligations?year=2026";
            _featureManagerMock.Setup(x => x.IsEnabledAsync(FeatureFlags.ShowPrnsOnCdp)).ReturnsAsync(true);
            var request = new SearchPrnsViewModel { FilterBy = "accepted-all" };
            var prnSearchResult = _fixture.Create<PrnSearchResultListViewModel>();
            prnSearchResult.PagingDetail = new PagingDetail { TotalPages = 2, PagingLink = string.Empty };
            _prnServiceMock.Setup(service => service.GetPrnSearchResultsAsync(request)).ReturnsAsync(prnSearchResult);

            var result = await _controller.SearchPrns(request, returnUrl);

            result.Should().BeOfType<ViewResult>();
            _controller.ViewData["BackLinkToDisplay"].Should().Be(returnUrl);
            prnSearchResult.ReturnUrl.Should().Be(returnUrl);
            prnSearchResult.PagingDetail.PagingLink.Should().Contain("&returnUrl=" + Uri.EscapeDataString(returnUrl) + "&page=");
        }

        [Test]
        public async Task SearchPrns_WithNoPrnsAndAnAllowedReturnUrl_LinksBackToIt()
        {
            const string returnUrl = WasteObligationsBaseAddress + "/cso/abc/obligations";
            _featureManagerMock.Setup(x => x.IsEnabledAsync(FeatureFlags.ShowPrnsOnCdp)).ReturnsAsync(true);
            _prnServiceMock.Setup(x => x.GetPrnSearchResultsAsync(It.IsAny<SearchPrnsViewModel>()))
                .ReturnsAsync(new PrnSearchResultListViewModel { ActivePageOfResults = [] });

            var response = await _controller.SearchPrns(new SearchPrnsViewModel(), returnUrl);

            response.Should().BeOfType<ViewResult>().Which.ViewName.Should().Be("SearchPrnsEmpty");
            _controller.ViewData["BackLinkToDisplay"].Should().Be(returnUrl);
        }

        [TestCase(null)]
        [TestCase("https://evil.example/producer/abc/obligations")]
        [TestCase("/producer/abc/obligations")]
        public async Task SearchPrns_WithoutAnAllowedReturnUrl_LinksBackToManageObligations(string? returnUrl)
        {
            const string obligationsHome = "/report-data/manage-your-recycling-obligations";
            _featureManagerMock.Setup(x => x.IsEnabledAsync(FeatureFlags.ShowPrnsOnCdp)).ReturnsAsync(true);
            var request = new SearchPrnsViewModel { FilterBy = "accepted-all" };
            var prnSearchResult = _fixture.Create<PrnSearchResultListViewModel>();
            prnSearchResult.PagingDetail = new PagingDetail { TotalPages = 2, PagingLink = string.Empty };
            _prnServiceMock.Setup(service => service.GetPrnSearchResultsAsync(request)).ReturnsAsync(prnSearchResult);
            _urlHelperMock.Setup(x => x.Content($"~/{PagePaths.Prns.ObligationsHome}")).Returns(obligationsHome);

            await _controller.SearchPrns(request, returnUrl);

            _controller.ViewData["BackLinkToDisplay"].Should().Be(obligationsHome);
            prnSearchResult.ReturnUrl.Should().BeNull();
            prnSearchResult.PagingDetail.PagingLink.Should().NotContain("returnUrl");
        }

        [Test]
        public async Task SearchPrns_WhenShowPrnsOnCdpIsOff_IgnoresAnAllowedReturnUrl()
        {
            const string obligationsHome = "/report-data/manage-your-recycling-obligations";
            const string returnUrl = WasteObligationsBaseAddress + "/producer/abc/obligations?year=2026";
            _featureManagerMock.Setup(x => x.IsEnabledAsync(FeatureFlags.ShowPrnsOnCdp)).ReturnsAsync(false);
            var request = new SearchPrnsViewModel { FilterBy = "accepted-all" };
            var prnSearchResult = _fixture.Create<PrnSearchResultListViewModel>();
            prnSearchResult.PagingDetail = new PagingDetail { TotalPages = 2, PagingLink = string.Empty };
            _prnServiceMock.Setup(service => service.GetPrnSearchResultsAsync(request)).ReturnsAsync(prnSearchResult);
            _urlHelperMock.Setup(x => x.Content($"~/{PagePaths.Prns.ObligationsHome}")).Returns(obligationsHome);

            await _controller.SearchPrns(request, returnUrl);

            _controller.ViewData["BackLinkToDisplay"].Should().Be(obligationsHome);
            prnSearchResult.ReturnUrl.Should().BeNull();
            prnSearchResult.PagingDetail.PagingLink.Should().NotContain("returnUrl");
        }

        [Test]
        public async Task SearchPrns_ShouldSaveToSession()
        {
            // Arrange
            var request = _fixture.Create<SearchPrnsViewModel>();
            var prnSearchResult = _fixture.Create<PrnSearchResultListViewModel>();
            _prnServiceMock.Setup(service => service.GetPrnSearchResultsAsync(request)).ReturnsAsync(prnSearchResult);
           
            // Act
            var result = await _controller.SearchPrns(request);

            // Assert
            _sessionManagerMock.Verify(x => x.SaveSessionAsync(It.IsAny<ISession>(), It.IsAny<FrontendSchemeRegistrationSession?>()), Times.Once);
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
            _controller.ViewData.Should().ContainKey("BackLinkToDisplay");
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase(PrnConstants.Filters.AwaitingAll)]
        public async Task SelectMultiplePrns_WhenDefaultFilterAndZeroMatches_ReturnsEmptyView(string filterBy)
        {
            var request = new SearchPrnsViewModel();
            request.FilterBy = filterBy;
            var zeroAwaitngPrns = new AwaitingAcceptancePrnsViewModel();
            zeroAwaitngPrns.Prns = new List<AwaitingAcceptanceResultViewModel>();
            _prnServiceMock.Setup(x => x.GetPrnAwaitingAcceptanceSearchResultsAsync(request)).ReturnsAsync(zeroAwaitngPrns);

            // Act
            var result = await _controller.SelectMultiplePrns(request) as ViewResult;

            var view = result.Should().BeOfType<ViewResult>().Which;
            view.ViewName.Should().Be("SelectMultiplePrnsEmpty");
            view.Model.Should().BeSameAs(zeroAwaitngPrns);
        }

        [Test]
        public async Task SelectMultiplePrns_WhenZeroMatches_ReturnsView()
        {
            var request = new SearchPrnsViewModel();
            request.FilterBy = "NotTheDefaultFilter";
            var zeroAwaitngPrns = new AwaitingAcceptancePrnsViewModel();
            zeroAwaitngPrns.Prns = new List<AwaitingAcceptanceResultViewModel>();
            _prnServiceMock.Setup(x => x.GetPrnAwaitingAcceptanceSearchResultsAsync(request)).ReturnsAsync(zeroAwaitngPrns);

            // Act
            var result = await _controller.SelectMultiplePrns(request) as ViewResult;

            var view = result.Should().BeOfType<ViewResult>().Which;
            view.ViewName.Should().BeNull();
        }

        [Test]
        public async Task SelectMultiplePrns_WhenObligationYearSelected_LoadsPrnsForThatYear()
        {
            var request = _fixture.Create<SearchPrnsViewModel>();
            var awaitingPrns = _fixture.Create<AwaitingAcceptancePrnsViewModel>();
            var session = new FrontendSchemeRegistrationSession();
            session.PrnSession.SelectedObligationYear = 2027;
            _sessionManagerMock.Setup(x => x.GetSessionAsync(It.IsAny<ISession>())).ReturnsAsync(session);
            _featureManagerMock.Setup(x => x.IsEnabledAsync(FeatureFlags.ShowMultiYearObligations)).ReturnsAsync(true);
            _prnServiceMock
                .Setup(x => x.GetPrnAwaitingAcceptanceSearchResultsForYearAsync(request, 2027))
                .ReturnsAsync(awaitingPrns);

            var result = await _controller.SelectMultiplePrns(request);

            result.Should().BeOfType<ViewResult>().Which.Model.Should().BeSameAs(awaitingPrns);
            _prnServiceMock.Verify(x => x.GetPrnAwaitingAcceptanceSearchResultsForYearAsync(request, 2027), Times.Once);
            _prnServiceMock.Verify(x => x.GetPrnAwaitingAcceptanceSearchResultsAsync(It.IsAny<SearchPrnsViewModel>()), Times.Never);
        }

        [Test]
        public async Task SelectMultiplePrns_WhenNoYearChosenAndMultiYearEnabled_LoadsPrnsForCurrentComplianceYear()
        {
            var request = _fixture.Create<SearchPrnsViewModel>();
            var awaitingPrns = _fixture.Create<AwaitingAcceptancePrnsViewModel>();
            _sessionManagerMock.Setup(x => x.GetSessionAsync(It.IsAny<ISession>())).ReturnsAsync(new FrontendSchemeRegistrationSession());
            _featureManagerMock.Setup(x => x.IsEnabledAsync(FeatureFlags.ShowMultiYearObligations)).ReturnsAsync(true);
            _prnServiceMock
                .Setup(x => x.GetPrnAwaitingAcceptanceSearchResultsForYearAsync(request, 2026))
                .ReturnsAsync(awaitingPrns);

            var result = await _controller.SelectMultiplePrns(request);

            result.Should().BeOfType<ViewResult>().Which.Model.Should().BeSameAs(awaitingPrns);
            awaitingPrns.SelectedObligationYear.Should().Be(2026);
            _prnServiceMock.Verify(x => x.GetPrnAwaitingAcceptanceSearchResultsAsync(It.IsAny<SearchPrnsViewModel>()), Times.Never);
        }

        [Test]
        public async Task SelectMultiplePrns_WhenMultiYearDisabled_IgnoresSelectedObligationYear()
        {
            var request = _fixture.Create<SearchPrnsViewModel>();
            var awaitingPrns = _fixture.Create<AwaitingAcceptancePrnsViewModel>();
            var session = new FrontendSchemeRegistrationSession();
            session.PrnSession.SelectedObligationYear = 2027;
            _sessionManagerMock.Setup(x => x.GetSessionAsync(It.IsAny<ISession>())).ReturnsAsync(session);
            _featureManagerMock.Setup(x => x.IsEnabledAsync(FeatureFlags.ShowMultiYearObligations)).ReturnsAsync(false);
            _prnServiceMock.Setup(x => x.GetPrnAwaitingAcceptanceSearchResultsAsync(request)).ReturnsAsync(awaitingPrns);

            var result = await _controller.SelectMultiplePrns(request);

            result.Should().BeOfType<ViewResult>().Which.Model.Should().BeSameAs(awaitingPrns);
            awaitingPrns.SelectedObligationYear.Should().BeNull();
            _prnServiceMock.Verify(x => x.GetPrnAwaitingAcceptanceSearchResultsForYearAsync(It.IsAny<SearchPrnsViewModel>(), It.IsAny<int>()), Times.Never);
        }

        [Test]
        public async Task SelectMultiplePrns_WhenMultiYearEnabledAndNoMatches_EmptyViewKeepsTheYear()
        {
            var request = new SearchPrnsViewModel();
            var session = new FrontendSchemeRegistrationSession();
            session.PrnSession.SelectedObligationYear = 2027;
            var zeroAwaitingPrns = new AwaitingAcceptancePrnsViewModel
            {
                Prns = new List<AwaitingAcceptanceResultViewModel>()
            };
            _sessionManagerMock.Setup(x => x.GetSessionAsync(It.IsAny<ISession>())).ReturnsAsync(session);
            _featureManagerMock.Setup(x => x.IsEnabledAsync(FeatureFlags.ShowMultiYearObligations)).ReturnsAsync(true);
            _prnServiceMock
                .Setup(x => x.GetPrnAwaitingAcceptanceSearchResultsForYearAsync(request, 2027))
                .ReturnsAsync(zeroAwaitingPrns);

            var view = (await _controller.SelectMultiplePrns(request)).Should().BeOfType<ViewResult>().Which;

            view.ViewName.Should().Be("SelectMultiplePrnsEmpty");
            view.Model.Should().BeSameAs(zeroAwaitingPrns);
            zeroAwaitingPrns.SelectedObligationYear.Should().Be(2027);
        }

        // Accept or reject single or multiple Prns. Step 1 of 5 zero selections
        [Test]
        public async Task SelectMultiplePrns_AddErrorsIntoModelStateIfAnyErrors()
        {
            _controller.TempData["NoPrnsSelected"] = "select_one_or_more_prns_or_perns_to_accept_them";
            var request = _fixture.Create<SearchPrnsViewModel>();
            var zeroAwaitngPrns = new AwaitingAcceptancePrnsViewModel();
            zeroAwaitngPrns.Prns = new List<AwaitingAcceptanceResultViewModel>();
            _prnServiceMock.Setup(x => x.GetPrnAwaitingAcceptanceSearchResultsAsync(request)).ReturnsAsync(zeroAwaitngPrns);

            // Act
            var result = await _controller.SelectMultiplePrns(request);

            // Assert
            _prnServiceMock.Verify(x => x.GetPrnAwaitingAcceptanceSearchResultsAsync(request), Times.Once);
            var view = result.Should().BeOfType<ViewResult>().Which;

            view.ViewData.ModelState.Count.Should().Be(1);
            view.ViewData.ModelState.GetModelStateEntry("Error").Value.Errors.Select(x => x.ErrorMessage)
                .Should().Contain("select_one_or_more_prns_or_perns_to_accept_them");
        }

        [Test]
        public async Task SelectMultiplePrns_ShouldSaveToSessio()
        {
            var request = _fixture.Create<SearchPrnsViewModel>();
            var awaitngPrns = _fixture.Create<AwaitingAcceptancePrnsViewModel>();
            _prnServiceMock.Setup(x => x.GetPrnAwaitingAcceptanceSearchResultsAsync(request)).ReturnsAsync(awaitngPrns);

            // Act
            var result = await _controller.SelectMultiplePrns(request);

            // Assert
            _sessionManagerMock.Verify(x => x.SaveSessionAsync(It.IsAny<ISession>(), It.IsAny<FrontendSchemeRegistrationSession?>()), Times.Once);
        }

        [Test]
        public async Task SelectMultiplePrns_ShouldSetFilterByToAwaitingAll_IfEmptyOrNull()
        {
            var request = _fixture.Create<SearchPrnsViewModel>();
            request.FilterBy = null;
            var awaitngPrns = _fixture.Create<AwaitingAcceptancePrnsViewModel>();
            _prnServiceMock.Setup(x => x.GetPrnAwaitingAcceptanceSearchResultsAsync(request)).ReturnsAsync(awaitngPrns);

            // Act
            var result = await _controller.SelectMultiplePrns(request);

            // Assert
            _sessionManagerMock.Verify(x => x.SaveSessionAsync(It.IsAny<ISession>(), It.IsAny<FrontendSchemeRegistrationSession?>()), Times.Once);
            request.FilterBy.Should().Be(PrnConstants.Filters.AwaitingAll);
        }

        [Test]
        public async Task SelectMultiplePrns_WhenNoTempDataError_DoesNotAddModelError()
        {
            // Arrange
            var request = _fixture.Create<SearchPrnsViewModel>();
            var awaitngPrns = _fixture.Create<AwaitingAcceptancePrnsViewModel>();
            _prnServiceMock.Setup(x => x.GetPrnAwaitingAcceptanceSearchResultsAsync(request)).ReturnsAsync(awaitngPrns);

            // Act
            var result = await _controller.SelectMultiplePrns(request);

            // Assert
            var view = result.Should().BeOfType<ViewResult>().Which;
            view.ViewData.ModelState.Count.Should().Be(0);
        }

        [Test]
        public async Task SelectMultiplePrns_ShouldReturnViewWithCorrectModel_WhenMatchesFound()
        {
            // Arrange
            var request = _fixture.Create<SearchPrnsViewModel>();
            var awaitngPrns = _fixture.Create<AwaitingAcceptancePrnsViewModel>();
            var testUrl = _fixture.Create<string>();
            _prnServiceMock.Setup(x => x.GetPrnAwaitingAcceptanceSearchResultsAsync(request)).ReturnsAsync(awaitngPrns);
            _urlHelperMock.Setup(x => x.Action(It.IsAny<UrlActionContext>())).Returns(testUrl);

            // Act
            var result = await _controller.SelectMultiplePrns(request);

            // Assert
            var view = result.Should().BeOfType<ViewResult>().Which;
            view.Model.Should().Be(awaitngPrns);

            var model = view.Model as AwaitingAcceptancePrnsViewModel;
            model.SelectedFilter.Should().Be(request.FilterBy);
            model.SelectedSort.Should().Be(request.SortBy);
            model.PagingDetail.PagingLink.Should().Be(testUrl + $"?sortBy={request.SortBy}&filterBy={request.FilterBy}&page=");

            _controller.ViewData.Should().ContainKey("BackLinkToDisplay");
        }

        [Test]
        public async Task SelectMultiplePrns_ShouldSaveSessionBackLink_WithCorrectContent()
        {
            // Arrange
            var request = _fixture.Create<SearchPrnsViewModel>();
            var awaitngPrns = _fixture.Create<AwaitingAcceptancePrnsViewModel>();
            _prnServiceMock.Setup(x => x.GetPrnAwaitingAcceptanceSearchResultsAsync(request)).ReturnsAsync(awaitngPrns);
            _urlHelperMock.Setup(x => x.Content(It.IsAny<string>())).Returns<string>(url => url);

            FrontendSchemeRegistrationSession savedSession = null;
            _sessionManagerMock
                .Setup(x => x.SaveSessionAsync(It.IsAny<ISession>(), It.IsAny<FrontendSchemeRegistrationSession>()))
                .Callback<ISession, FrontendSchemeRegistrationSession>((_, session) => savedSession = session)
                .Returns(Task.CompletedTask);

            // Act
            await _controller.SelectMultiplePrns(request);

            // Assert
            savedSession.Should().NotBeNull();
            savedSession.PrnSession.Backlinks["SelectSinglePrn"].Should().Be($"~/{PagePaths.Prns.ShowAwaitingAcceptance}");
        }

        // Accept or reject single Prn. Step 2 of 5 when accepting or rejecting single PRN
        [Test]
        public async Task SelectSinglePrn_LoadTheStandardResponse()
        {
            _prnServiceMock.Setup(x => x.GetPrnByExternalIdAsync(It.IsAny<Guid>())).ReturnsAsync(new PrnViewModel());

            // Act
            var result = await _controller.SelectSinglePrn(Guid.NewGuid()) as ViewResult;

            // Assert
            result.ViewName.Should().BeNull();
            result.ViewData.Model.Should().NotBeNull();

            _controller.ViewData.Should().ContainKey("BackLinkToDisplay");
            _sessionManagerMock.Verify(x => x.GetSessionAsync(It.IsAny<ISession>()), Times.Once);
        }


        [Test]
        public async Task SelectSinglePrn_UsesBackLinkFromSession_WhenPresent()
        {
            var session = new FrontendSchemeRegistrationSession();
            session.PrnSession.Backlinks["SelectSinglePrn"] = "/report-data/search-prns";
            _sessionManagerMock.Setup(x => x.GetSessionAsync(It.IsAny<ISession>())).ReturnsAsync(session);
            _prnServiceMock.Setup(x => x.GetPrnByExternalIdAsync(It.IsAny<Guid>())).ReturnsAsync(new PrnViewModel());

            // Act
            var result = await _controller.SelectSinglePrn(Guid.NewGuid()) as ViewResult;

            // Assert
            result.ViewName.Should().BeNull();
            ((string)_controller.ViewBag.BackLinkToDisplay).Should().Be("/report-data/search-prns");
        }

        [Test]
        public async Task SelectSinglePrn_ClearsPreviouslyChosenAcceptanceYear_ForThatPrn()
        {
            var id = Guid.NewGuid();
            var session = new FrontendSchemeRegistrationSession();
            session.PrnSession.SelectedAcceptanceYearPrnId = id;
            session.PrnSession.SelectedAcceptanceYear = 2027;
            _sessionManagerMock.Setup(x => x.GetSessionAsync(It.IsAny<ISession>())).ReturnsAsync(session);
            _prnServiceMock.Setup(x => x.GetPrnByExternalIdAsync(id)).ReturnsAsync(new PrnViewModel());

            // Act
            await _controller.SelectSinglePrn(id);

            // Assert
            session.PrnSession.SelectedAcceptanceYearPrnId.Should().BeNull();
            session.PrnSession.SelectedAcceptanceYear.Should().BeNull();
            _sessionManagerMock.Verify(x => x.SaveSessionAsync(It.IsAny<ISession>(), session), Times.Once);
        }

        [Test]
        public async Task DownloadPrnsToCsv_WhenZeroPrns_ReturnsEmptyView()
        {
            string data = string.Empty;
            var stream = new MemoryStream(Encoding.UTF8.GetBytes(data));
            _prnServiceMock.Setup(x => x.GetPrnsCsvStreamAsync(null)).ReturnsAsync(stream);

            var response = await _controller.DownloadPrnsToCsv() as ViewResult;

            var view = response.Should().BeOfType<ViewResult>().Which;
            view.ViewName.Should().Be("CsvEmpty");
        }

        [Test]
        public async Task DownloadPrnsToCsv_WithYear_PassesYearToService()
        {
            var stream = new MemoryStream(Encoding.UTF8.GetBytes("csv"));
            _prnServiceMock.Setup(x => x.GetPrnsCsvStreamAsync(2027)).ReturnsAsync(stream);

            var response = await _controller.DownloadPrnsToCsv(2027);

            var file = response.Should().BeOfType<FileStreamResult>().Which;
            file.FileDownloadName.Should().Be("PRNDetail_2027.csv");
            _prnServiceMock.Verify(x => x.GetPrnsCsvStreamAsync(2027), Times.Once);
        }

        [Test]
        public async Task DownloadPrnsToCsv_WhenNoPrnsForSelectedYear_ReturnsEmptyViewForThatYear()
        {
            // the user has notes for 2026 but none for 2027, so the service returns an empty stream for 2027
            _prnServiceMock.Setup(x => x.GetPrnsCsvStreamAsync(2027)).ReturnsAsync(new MemoryStream());

            var response = await _controller.DownloadPrnsToCsv(2027);

            var view = response.Should().BeOfType<ViewResult>().Which;
            view.ViewName.Should().Be("CsvEmpty");
            view.Model.Should().Be(2027);
        }

        [TestCase("this,is,csv,test,string")]
        public async Task DownloadPrnsToCsv_ReturnsCsvFile(string data)
        {
            var stream = new MemoryStream(Encoding.UTF8.GetBytes(data));
            _prnServiceMock.Setup(x => x.GetPrnsCsvStreamAsync(null)).ReturnsAsync(stream);

            var response = await _controller.DownloadPrnsToCsv();
            var file = response.Should().BeOfType<FileStreamResult>().Which;

            using (StreamReader reader = new(file.FileStream))
                reader.ReadToEnd().Should().Be(data);

            file.FileDownloadName.Should().Be("PRNDetail.csv");
            file.ContentType.Should().Be("text/csv");
        }

        [Test]
        public async Task DownloadPrn_CallsDownloadPrnAsync_AndReturnsOkObjectResult()
        {
            // Arrange
            var prnId = Guid.NewGuid();
            var expectedResult = new OkObjectResult(new { fileName = "PRN123", htmlContent = "<html><body>Sample Content</body></html>" });
            _mockDownloadPrnService
                .Setup(x => x.DownloadPrnAsync(prnId, "SelectSinglePrn", It.IsAny<ActionContext>()))
                .ReturnsAsync(expectedResult);
            // Act
            var result = await _controller.DownloadPrn(prnId) as OkObjectResult;
            // Assert
            result.Should().NotBeNull();
            result.Value.Should().BeEquivalentTo(new { fileName = "PRN123", htmlContent = "<html><body>Sample Content</body></html>" });
            _mockDownloadPrnService.Verify(x => x.DownloadPrnAsync(prnId, "SelectSinglePrn", It.IsAny<ActionContext>()), Times.Once);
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
        public async Task SearchPrns_WhenShowPrnsOnCdp_LinksAwaitingAcceptedAndRejectedNotesToEprNextGenForTheYear()
        {
            var organisationId = Guid.NewGuid();
            GivenSignedInAs(new Organisation { Id = organisationId, OrganisationRole = OrganisationRoles.Producer });
            _featureManagerMock.Setup(f => f.IsEnabledAsync(FeatureFlags.ShowPrnsOnCdp)).ReturnsAsync(true);
            var results = SearchResultsWithEachStatus(2026);
            _prnServiceMock.Setup(x => x.GetPrnSearchResultsAsync(It.IsAny<SearchPrnsViewModel>())).ReturnsAsync(results);

            var response = await _controller.SearchPrns(new SearchPrnsViewModel());

            var model = response.Should().BeOfType<ViewResult>().Which.Model.Should().BeOfType<PrnSearchResultListViewModel>().Which;
            var prns = model.ActivePageOfResults;
            prns[0].PrnHref.Should().Be($"{WasteObligationsBaseAddress}/producer/{organisationId}/prns/{prns[0].ExternalId}?year=2026&from=search");
            prns[1].PrnHref.Should().Be($"{WasteObligationsBaseAddress}/producer/{organisationId}/prns/{prns[1].ExternalId}?year=2026&from=search");
            prns[2].PrnHref.Should().Be($"{WasteObligationsBaseAddress}/producer/{organisationId}/prns/{prns[2].ExternalId}?year=2026&from=search");
            prns[3].PrnHref.Should().BeNull();
        }

        [Test]
        public async Task SearchPrns_WhenShowPrnsOnCdpForAComplianceScheme_LinksToTheSelectedScheme()
        {
            var schemeId = Guid.NewGuid();
            GivenSignedInAs(
                new Organisation { Id = Guid.NewGuid(), OrganisationRole = OrganisationRoles.ComplianceScheme },
                new RegistrationSession { SelectedComplianceScheme = new ComplianceSchemeDto { Id = schemeId } });
            _featureManagerMock.Setup(f => f.IsEnabledAsync(FeatureFlags.ShowPrnsOnCdp)).ReturnsAsync(true);
            var results = SearchResultsWithEachStatus(2025);
            _prnServiceMock.Setup(x => x.GetPrnSearchResultsAsync(It.IsAny<SearchPrnsViewModel>())).ReturnsAsync(results);

            var response = await _controller.SearchPrns(new SearchPrnsViewModel());

            var prns = response.Should().BeOfType<ViewResult>().Which.Model.Should().BeOfType<PrnSearchResultListViewModel>().Which.ActivePageOfResults;
            prns[0].PrnHref.Should().Be($"{WasteObligationsBaseAddress}/cso/{schemeId}/prns/{prns[0].ExternalId}?year=2025&from=search");
        }

        [Test]
        public async Task SearchPrns_WhenShowPrnsOnCdpIsOff_KeepsThePackagingLinks()
        {
            GivenSignedInAs(new Organisation { Id = Guid.NewGuid(), OrganisationRole = OrganisationRoles.Producer });
            _featureManagerMock.Setup(f => f.IsEnabledAsync(FeatureFlags.ShowPrnsOnCdp)).ReturnsAsync(false);
            var results = SearchResultsWithEachStatus(2026);
            _prnServiceMock.Setup(x => x.GetPrnSearchResultsAsync(It.IsAny<SearchPrnsViewModel>())).ReturnsAsync(results);

            var response = await _controller.SearchPrns(new SearchPrnsViewModel());

            response.Should().BeOfType<ViewResult>().Which.Model.Should().BeOfType<PrnSearchResultListViewModel>()
                .Which.ActivePageOfResults.Should().OnlyContain(prn => prn.PrnHref == null);
        }
        [Test]
        public async Task SearchPrns_WhenAYearWasChosen_LinksToTheChosenYearNotTheCurrentOne()
        {
            var organisationId = Guid.NewGuid();
            GivenSignedInAs(new Organisation { Id = organisationId, OrganisationRole = OrganisationRoles.Producer }, selectedObligationYear: 2025);
            _featureManagerMock.Setup(f => f.IsEnabledAsync(FeatureFlags.ShowPrnsOnCdp)).ReturnsAsync(true);
            _prnServiceMock.Setup(x => x.GetPrnSearchResultsAsync(It.IsAny<SearchPrnsViewModel>())).ReturnsAsync(SearchResultsWithEachStatus(2026));

            var response = await _controller.SearchPrns(new SearchPrnsViewModel());

            var prns = response.Should().BeOfType<ViewResult>().Which.Model.Should().BeOfType<PrnSearchResultListViewModel>().Which.ActivePageOfResults;
            prns[0].PrnHref.Should().Be($"{WasteObligationsBaseAddress}/producer/{organisationId}/prns/{prns[0].ExternalId}?year=2025&from=search");
        }

        [Test]
        public async Task SearchPrns_WhenTheUserHasNoUserData_KeepsThePackagingLinks()
        {
            _featureManagerMock.Setup(f => f.IsEnabledAsync(FeatureFlags.ShowPrnsOnCdp)).ReturnsAsync(true);
            _prnServiceMock.Setup(x => x.GetPrnSearchResultsAsync(It.IsAny<SearchPrnsViewModel>())).ReturnsAsync(SearchResultsWithEachStatus(2026));

            var response = await _controller.SearchPrns(new SearchPrnsViewModel());

            response.Should().BeOfType<ViewResult>().Which.Model.Should().BeOfType<PrnSearchResultListViewModel>()
                .Which.ActivePageOfResults.Should().OnlyContain(prn => prn.PrnHref == null);
        }
    }
}
