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
    private readonly IPrnService _prnService;
    private readonly ISessionManager<FrontendSchemeRegistrationSession> _sessionManager;
    private readonly IOptions<CsocOptions> _csocOptions;

    public PrnsController(IPrnService prnService, ISessionManager<FrontendSchemeRegistrationSession> sessionManager,
                          IOptions<CsocOptions> csocOptions)
    {
        _csocOptions = csocOptions;
        _prnService = prnService;
        _sessionManager = sessionManager;
    }

	[HttpGet]
	[Route(PagePaths.Prns.Search)]
	[RequestedObligationYear]
	public async Task<IActionResult> SearchPrns([FromQuery] SearchPrnsViewModel request)
	{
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

		var qs = $"?search={request.Search}&sortBy={request.SortBy}&filterBy={request.FilterBy}&page=";

        if (prnsResultViewModel != null)
        {
            prnsResultViewModel.PagingDetail.PagingLink = Url.Action(nameof(SearchPrns)) + qs;
            await SetEprNextGenPrnLinksAsync(prnsResultViewModel);
        }

        // No Back link: reached from EPR Next Gen, it would lead into the Azure journey. Until the search is
        // rebuilt on EPR Next Gen, the browser's back button is the way back.
        return View(prnsResultViewModel);
    }

    // Every note opens on EPR Next Gen, whatever its status, for the year the user chose (the current compliance year
    // if none).
    private async Task SetEprNextGenPrnLinksAsync(PrnSearchResultListViewModel searchResults)
    {
        var organisation = User.HasClaim(claim => claim.Type == ClaimTypes.UserData)
            ? User.GetUserData().Organisations?.FirstOrDefault()
            : null;
        if (organisation is null)
        {
            return;
        }

        var session = await _sessionManager.GetSessionAsync(HttpContext.Session);
        var year = session?.PrnSession?.SelectedObligationYear ?? searchResults.ComplianceYear;

        foreach (var prn in searchResults.ActivePageOfResults)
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
}
