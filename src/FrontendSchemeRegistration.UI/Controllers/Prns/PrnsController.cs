using System.Security.Claims;
using EPR.Common.Authorization.Sessions;
using FrontendSchemeRegistration.Application.Constants;
using FrontendSchemeRegistration.Application.Extensions;
using FrontendSchemeRegistration.Application.Options;
using FrontendSchemeRegistration.UI.Attributes.ActionFilters;
using FrontendSchemeRegistration.UI.Constants;
using FrontendSchemeRegistration.UI.Extensions;
using FrontendSchemeRegistration.UI.Helpers;
using FrontendSchemeRegistration.UI.Services.Interfaces;
using FrontendSchemeRegistration.UI.Sessions;
using FrontendSchemeRegistration.UI.ViewModels.Prns;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Microsoft.FeatureManagement;
using Microsoft.FeatureManagement.Mvc;
using Newtonsoft.Json;

namespace FrontendSchemeRegistration.UI.Controllers.Prns;

[FeatureGate(FeatureFlags.ShowPrn)]
[ServiceFilter(typeof(ComplianceSchemeIdHttpContextFilterAttribute))]
public class PrnsController : Controller
{
    private const string ShowPrnPageName = "SelectSinglePrn";
    private const string NoPrnsSelected = "NoPrnsSelected";
    private const string FileName = "PRNDetail.csv";
    private const string MimeType = "text/csv";
    private readonly IPrnService _prnService;
    private readonly IDownloadPrnService _downloadPrnService;
    private readonly ISessionManager<FrontendSchemeRegistrationSession> _sessionManager;
    private readonly IFeatureManager _featureManager;
    private readonly TimeProvider _timeProvider;
    private readonly IOptions<CsocOptions> _csocOptions;

    public PrnsController(IPrnService prnService, ISessionManager<FrontendSchemeRegistrationSession> sessionManager,
                          IDownloadPrnService downloadPrnService, IFeatureManager featureManager, TimeProvider timeProvider,
                          IOptions<CsocOptions> csocOptions)
    {
        _csocOptions = csocOptions;
        _featureManager = featureManager;
        _timeProvider = timeProvider;
        _prnService = prnService;
        _sessionManager = sessionManager;
        _downloadPrnService = downloadPrnService;
    }

	[HttpGet]
	[Route(PagePaths.Prns.Search)]
	[RequestedObligationYear]
	public async Task<IActionResult> SearchPrns([FromQuery] SearchPrnsViewModel request, [FromQuery] string? returnUrl = null)
	{
		// Only the EPR Next Gen pages send a way back, and only while they show the PRNs
		var allowedReturnUrl = await _featureManager.IsEnabledAsync(FeatureFlags.ShowPrnsOnCdp)
			? ReturnUrlHelper.GetAllowedReturnUrl(returnUrl, _csocOptions.Value)
			: null;
		if (allowedReturnUrl is not null)
		{
			// Set before the empty-results returns below, so those pages also lead back
			ViewBag.BackLinkToDisplay = allowedReturnUrl;
		}

		var prnsResultViewModel = await _prnService.GetPrnSearchResultsAsync(request);

        // stop, there are zero matching PRNs
        if (prnsResultViewModel?.ActivePageOfResults.Count == 0)
        {
            var newRequest = new SearchPrnsViewModel();
            if (JsonConvert.SerializeObject(request) == JsonConvert.SerializeObject(newRequest))
            {
                return View("SearchPrnsEmpty");
            }

            var allResults = await _prnService.GetPrnSearchResultsAsync(newRequest);
            if (allResults?.ActivePageOfResults.Count == 0)
            {
                return View("SearchPrnsEmpty");
            }
        }

        if (request.Source == "button" && string.IsNullOrWhiteSpace(request.Search))
		{
				ViewData.ModelState.AddModelError("search", "enter_prn_or_pern_number");
		}

		var returnUrlQuery = allowedReturnUrl is null ? string.Empty : $"&returnUrl={Uri.EscapeDataString(allowedReturnUrl)}";
		var qs = $"?search={request.Search}&sortBy={request.SortBy}&filterBy={request.FilterBy}{returnUrlQuery}&page=";

        if (prnsResultViewModel != null)
        {
            prnsResultViewModel.PagingDetail.PagingLink = Url.Action(nameof(SearchPrns)) + qs;
            prnsResultViewModel.ReturnUrl = allowedReturnUrl;
            await SetEprNextGenPrnLinksAsync(prnsResultViewModel);
        }

        await SetSessionBackLinkForShowPrnPage(Url.Action(nameof(SearchPrns)) + qs + request.Page);
        ViewBag.BackLinkToDisplay = allowedReturnUrl ?? Url.Content($"~/{PagePaths.Prns.ObligationsHome}");

        return View(prnsResultViewModel);
    }

    // Select single or multiple Prns to accept or reject. Step 1 of 5 choose PRN(s) from list
    [HttpGet]
    [HttpPost]
    [Route(PagePaths.Prns.ShowAwaitingAcceptance)]
    [RequestedObligationYear]
    [RedirectPastObligationYear]
    public async Task<IActionResult> SelectMultiplePrns(SearchPrnsViewModel request)
    {
        if (TempData[NoPrnsSelected] != null)
        {
            ViewData.ModelState.AddModelError("Error", TempData[NoPrnsSelected].ToString());
        }

        if (string.IsNullOrEmpty(request.FilterBy))
        {
            request.FilterBy = PrnConstants.Filters.AwaitingAll;
        }

        // The Manage Obligations year (set on the Choose a year page) limits the list to PRNs that can be accepted into it.
        // With multi-year obligations off, a year left in the session must not filter the list: the obligations page
        // ignores it and shows the compliance year.
        var session = await _sessionManager.GetSessionAsync(HttpContext.Session);
        int? selectedYear = null;
        if (await _featureManager.IsEnabledAsync(FeatureFlags.ShowMultiYearObligations))
        {
            // Reaching the list without choosing a year (bookmark, fresh sign-in) falls back to the current compliance year
            selectedYear = session?.PrnSession.SelectedObligationYear ?? _timeProvider.GetUtcNow().GetComplianceYear();
        }

        var awaitingAcceptanceViewModel = selectedYear is { } year
            ? await _prnService.GetPrnAwaitingAcceptanceSearchResultsForYearAsync(request, year)
            : await _prnService.GetPrnAwaitingAcceptanceSearchResultsAsync(request);

        awaitingAcceptanceViewModel.SelectedObligationYear = selectedYear;

        // stop, there are zero PRNs awaiting acceptance
        if ((awaitingAcceptanceViewModel.Prns.Count == 0) && (request.FilterBy == PrnConstants.Filters.AwaitingAll))
        {
            return View("SelectMultiplePrnsEmpty", awaitingAcceptanceViewModel);
        }

		await SetSessionBackLinkForShowPrnPage(Url?.Content(string.Concat("~/", PagePaths.Prns.ShowAwaitingAcceptance)));
        ViewBag.BackLinkToDisplay = Url.Content($"~/{PagePaths.Prns.ObligationsHome}");
        awaitingAcceptanceViewModel.SelectedFilter = request.FilterBy;
        awaitingAcceptanceViewModel.SelectedSort = request.SortBy;
        var qs = $"?sortBy={request.SortBy}&filterBy={request.FilterBy}&page=";
        awaitingAcceptanceViewModel.PagingDetail.PagingLink = Url.Action(nameof(SelectMultiplePrns)) + qs;
        return View(awaitingAcceptanceViewModel);
    }

    // Accept or reject single Prn. Step 2 of 5 for single PRN not multiple PRNS, show details of PRN
    [HttpGet]
    [Route(PagePaths.Prns.ShowSelected + "/{id:guid}")]
    [RequestedObligationYear]
    public async Task<IActionResult> SelectSinglePrn(Guid id)
    {
        var session = await _sessionManager.GetSessionAsync(HttpContext.Session) ?? new FrontendSchemeRegistrationSession();
        var backLink = session.PrnSession.Backlinks[ShowPrnPageName];
        ViewBag.BackLinkToDisplay = (backLink != null)? backLink.ToString(): Url?.Content(string.Concat("~/", PagePaths.Prns.ShowAwaitingAcceptance));

        // Arriving at the PRN details page (e.g. "No, go back" from the confirm page) restarts the accept journey,
        // so any previously chosen acceptance year is discarded and the year question is asked again.
        if (session.PrnSession.SelectedAcceptanceYearPrnId == id)
        {
            session.PrnSession.SelectedAcceptanceYearPrnId = null;
            session.PrnSession.SelectedAcceptanceYear = null;
            await _sessionManager.SaveSessionAsync(HttpContext.Session, session);
        }

        var prn = await _prnService.GetPrnByExternalIdAsync(id);
        return View(prn);
    }

    [HttpGet]
    [Route(PagePaths.Prns.DownloadSelectedPRNPdf + "/{id:guid}")]
    public async Task<IActionResult> DownloadPrn(Guid id)
    {
        var actionContext = new ActionContext(HttpContext, RouteData, ControllerContext.ActionDescriptor, ModelState);
        return await _downloadPrnService.DownloadPrnAsync(id, "SelectSinglePrn", actionContext);
    }

    [HttpGet]
    [Route(PagePaths.Prns.DownloadAllPRNsAndPERNs)]
    public async Task<IActionResult> DownloadPrnsToCsv(int? year = null)
    {
        var stream = await _prnService.GetPrnsCsvStreamAsync(year);

        // stop, there are zero PRNs to download
        if (stream.Length == 0)
        {
            return View("CsvEmpty", year);
        }

        return File(stream, MimeType, year is { } fileYear ? $"PRNDetail_{fileYear}.csv" : FileName);
    }

    // With ShowPrnsOnCdp on, awaiting acceptance, accepted and rejected notes open on EPR Next Gen, for the year the
    // user chose (the current compliance year if none). Cancelled notes have no EPR Next Gen view, so they keep the
    // packaging PRN page.
    private async Task SetEprNextGenPrnLinksAsync(PrnSearchResultListViewModel searchResults)
    {
        if (!await _featureManager.IsEnabledAsync(FeatureFlags.ShowPrnsOnCdp))
        {
            return;
        }

        var organisation = User.HasClaim(claim => claim.Type == ClaimTypes.UserData)
            ? User.GetUserData().Organisations?.FirstOrDefault()
            : null;
        if (organisation is null)
        {
            return;
        }

        var session = await _sessionManager.GetSessionAsync(HttpContext.Session);
        var year = session?.PrnSession?.SelectedObligationYear ?? searchResults.ComplianceYear;

        foreach (var prn in searchResults.ActivePageOfResults.Where(prn =>
                     prn.ApprovalStatus is PrnStatus.AwaitingAcceptance or PrnStatus.Accepted or PrnStatus.Rejected))
        {
            prn.PrnHref = CsocHelper.GetPrnUrl(
                _csocOptions.Value.WasteObligationsBaseAddress,
                organisation,
                session?.RegistrationSession,
                prn.ExternalId,
                year,
                fromSearch: true);
        }
    }

    private async Task SetSessionBackLinkForShowPrnPage(string backLink)
    {
        var session = await _sessionManager.GetSessionAsync(HttpContext.Session) ?? new FrontendSchemeRegistrationSession();
        session.PrnSession.Backlinks[ShowPrnPageName] = backLink;
        _sessionManager.SaveSessionAsync(HttpContext.Session, session);
    }
}