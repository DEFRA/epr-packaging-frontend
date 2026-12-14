using FrontendSchemeRegistration.UI.Attributes.ActionFilters;
using FrontendSchemeRegistration.UI.Constants;

namespace FrontendSchemeRegistration.UI.Controllers.Cookies;

using Application.Constants;
using Application.Options;
using Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;
using Microsoft.FeatureManagement;
using ViewModels;

[AllowAnonymous]
public class CookiesController : Controller
{
    private readonly ICookieService _cookieService;
    private readonly CookieOptions _eprCookieOptions;
    private readonly GoogleAnalyticsOptions _googleAnalyticsOptions;
    private readonly IFeatureManager _featureManager;

    public CookiesController(
        ICookieService cookieService,
        IOptions<CookieOptions> eprCookieOptions,
        IOptions<GoogleAnalyticsOptions> googleAnalyticsOptions,
        IFeatureManager featureManager)
    {
        _featureManager = featureManager;
        _cookieService = cookieService;
        _eprCookieOptions = eprCookieOptions.Value;
        _googleAnalyticsOptions = googleAnalyticsOptions.Value;
    }

    [Route(PagePaths.Cookies)]
    public IActionResult Detail(string returnUrl, bool? cookiesAccepted = null)
    {
        var allowedBackValues = new List<string> { "/report-data", "/create-account", "/manage-account" };
        var validBackLink = !string.IsNullOrWhiteSpace(returnUrl) && allowedBackValues.Exists(a => returnUrl.StartsWith(a));

        string returnUrlAddress = validBackLink ? returnUrl : Url.Content("~/");

        var hasUserAcceptedCookies = cookiesAccepted != null ? cookiesAccepted.Value : _cookieService.HasUserAcceptedCookies(Request.Cookies);

        var cookieViewModel = new CookieDetailViewModel
        {
            SessionCookieName = _eprCookieOptions.SessionCookieName,
            CookiePolicyCookieName = _eprCookieOptions.CookiePolicyCookieName,
            AntiForgeryCookieName = _eprCookieOptions.AntiForgeryCookieName,
            GoogleAnalyticsDefaultCookieName = _googleAnalyticsOptions.DefaultCookieName,
            GoogleAnalyticsAdditionalCookieName = _googleAnalyticsOptions.AdditionalCookieName,
            AuthenticationCookieName = _eprCookieOptions.AuthenticationCookieName,
            TsCookieName = _eprCookieOptions.TsCookieName,
            TempDataCookieName = _eprCookieOptions.TempDataCookie,
            B2CCookieName = _eprCookieOptions.B2CCookieName,
            CorrelationCookieName = _eprCookieOptions.CorrelationCookieName,
            OpenIdCookieName = _eprCookieOptions.OpenIdCookieName,
            JsEnabledCookieName = _eprCookieOptions.JsEnabledCookieName,
            JsVerifiedCookieName = _eprCookieOptions.JsVerifiedCookieName,
            CookiesAccepted = hasUserAcceptedCookies,
            ReturnUrl = returnUrlAddress,
            ShowAcknowledgement = cookiesAccepted != null
        };

        ViewBag.BackLinkToDisplay = returnUrlAddress;
        ViewBag.CurrentPage = returnUrlAddress;

        return View(cookieViewModel);
    }

    [HttpPost]
    [Route(PagePaths.Cookies)]
    public IActionResult Detail(string returnUrl, string cookiesAccepted)
    {
        _cookieService.SetCookieAcceptance(cookiesAccepted == CookieAcceptance.Accept, Request.Cookies, Response.Cookies);
        TempData[CookieAcceptance.CookieAcknowledgement] = cookiesAccepted;

        return Detail(returnUrl, cookiesAccepted == CookieAcceptance.Accept);
    }

    [HttpPost]
    [Route(PagePaths.UpdateCookieAcceptance)]
    public async Task<LocalRedirectResult> UpdateAcceptance(string returnUrl, string cookies)
    {
        _cookieService.SetCookieAcceptance(cookies == CookieAcceptance.Accept, Request.Cookies, Response.Cookies);
        TempData[CookieAcceptance.CookieAcknowledgement] = cookies;

        return await ReturnToAsync(returnUrl);
    }

    [HttpPost]
    [Route(PagePaths.AcknowledgeCookieAcceptance)]
    public async Task<LocalRedirectResult> AcknowledgeAcceptance(string returnUrl)
    {
        return await ReturnToAsync(returnUrl);
    }

    // The page the banner was on may redirect to CDP by now, which the page's content security policy blocks after a
    // form post unless the address is marked.
    private async Task<LocalRedirectResult> ReturnToAsync(string returnUrl)
    {
        if (!await _featureManager.IsEnabledAsync(FeatureFlags.ShowPrnsOnCdp))
        {
            return LocalRedirect(returnUrl);
        }

        returnUrl = QueryHelpers.AddQueryString(returnUrl, RedirectToCdpFilter.AfterSubmitQuery, bool.TrueString);

        // A confirmation of a bulk accept is only kept on Azure when it says so, and the page open before the
        // switch has no such marker.
        var path = returnUrl.Split('?')[0].TrimEnd('/');
        return LocalRedirect(path.EndsWith($"/{PagePaths.Prns.AcceptedMany}", StringComparison.OrdinalIgnoreCase)
            ? QueryHelpers.AddQueryString(returnUrl, RedirectToCdpFilter.AfterBulkAcceptQuery, bool.TrueString)
            : returnUrl);
    }
}