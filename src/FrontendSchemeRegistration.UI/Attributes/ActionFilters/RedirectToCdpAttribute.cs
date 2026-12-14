namespace FrontendSchemeRegistration.UI.Attributes.ActionFilters;

using System.Globalization;
using System.Security.Claims;
using System.Text.Encodings.Web;
using EPR.Common.Authorization.Models;
using EPR.Common.Authorization.Sessions;
using FrontendSchemeRegistration.Application.Constants;
using FrontendSchemeRegistration.Application.DTOs.ComplianceScheme;
using FrontendSchemeRegistration.Application.Extensions;
using FrontendSchemeRegistration.Application.Options;
using FrontendSchemeRegistration.Application.Services.Interfaces;
using FrontendSchemeRegistration.UI.Constants;
using FrontendSchemeRegistration.UI.Controllers;
using FrontendSchemeRegistration.UI.Controllers.ControllerExtensions;
using FrontendSchemeRegistration.UI.Controllers.Prns;
using FrontendSchemeRegistration.UI.Extensions;
using FrontendSchemeRegistration.UI.Helpers;
using FrontendSchemeRegistration.UI.Sessions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.FeatureManagement;

/// <summary>
///     Redirects a page load of an Azure obligations or PRN page to the matching page on the Waste Obligations service
///     when the redirect is switched on, so that an old link opens the current page. Runs before the filters that change the
///     session, so that nothing is accepted, rejected or selected on the way.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public class RedirectToCdpAttribute : TypeFilterAttribute
{
    public RedirectToCdpAttribute(CdpPage page) : base(typeof(RedirectToCdpFilter))
    {
        Arguments = [page];
        Order = -1000;
    }
}

public class RedirectToCdpFilter(
    CdpPage page,
    ISessionManager<FrontendSchemeRegistrationSession> sessionManager,
    IComplianceSchemeService complianceSchemeService,
    IFeatureManager featureManager,
    IOptions<CsocOptions> csocOptions,
    TimeProvider timeProvider,
    ILogger<RedirectToCdpFilter> logger) : IAsyncActionFilter
{
    /// <summary>
    ///     On the address of the page that follows a form sent from an Azure page that was already open when the
    ///     redirect was switched on. That page's content security policy blocks a form post that is redirected to
    ///     another site.
    /// </summary>
    public const string AfterSubmitQuery = "afterSubmit";

    /// <summary>
    ///     On the address of the confirmation that follows a bulk accept from such a page. CDP only confirms notes
    ///     accepted there, so the Azure page is shown.
    /// </summary>
    public const string AfterBulkAcceptQuery = "afterBulkAccept";

    /// <summary>
    ///     The route values for the page that follows a form, marked when that page redirects to CDP.
    /// </summary>
    public static async Task<RouteValueDictionary> AfterSubmitAsync(
        IFeatureManager featureManager,
        object? routeValues = null,
        string marker = AfterSubmitQuery)
    {
        var values = new RouteValueDictionary(routeValues);
        if (await featureManager.IsEnabledAsync(FeatureFlags.ShowPrnsOnCdp))
        {
            values[marker] = true;
        }

        return values;
    }

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var redirect = await ConfirmsABulkAcceptAsync(context) ? null : await GetRedirectAsync(context);
        if (redirect is null)
        {
            await next();
            return;
        }

        context.Result = context.HttpContext.Request.Query.ContainsKey(AfterSubmitQuery) && redirect is RedirectResult cdp
            ? ForwardTo(cdp.Url, context.HttpContext)
            : redirect;
    }

    // Only the confirmation itself, and only when there are notes for it to confirm, so that the marker on any other
    // address does not keep an Azure page open.
    private async Task<bool> ConfirmsABulkAcceptAsync(ActionExecutingContext context)
    {
        if (!context.HttpContext.Request.Query.ContainsKey(AfterBulkAcceptQuery) ||
            context.ActionDescriptor is not ControllerActionDescriptor { ActionName: nameof(PrnsAcceptController.AcceptedPrns) })
        {
            return false;
        }

        var session = await sessionManager.GetSessionAsync(context.HttpContext.Session);
        return session?.PrnSession?.SelectedPrnIds is { Count: > 0 };
    }

    // A page that moves the browser on, which the content security policy allows where it blocks a redirect. If the
    // refresh does not run, the link is what the user gets, in the language they chose.
    private static ContentResult ForwardTo(string url, HttpContext httpContext)
    {
        var encodedUrl = HtmlEncoder.Default.Encode(url);
        var language = HtmlEncoder.Default.Encode(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);
        var text = HtmlEncoder.Default.Encode(
            httpContext.RequestServices?.GetService<IStringLocalizer<SharedResources>>()?["continue"].Value ?? "Continue");
        return new ContentResult
        {
            ContentType = "text/html; charset=utf-8",
            Content = $"<!DOCTYPE html><html lang=\"{language}\"><head><meta charset=\"utf-8\"><title>{text}</title>" +
                      $"<meta http-equiv=\"refresh\" content=\"0;url={encodedUrl}\"></head><body><a href=\"{encodedUrl}\">{text}</a></body></html>"
        };
    }

    private async Task<IActionResult?> GetRedirectAsync(ActionExecutingContext context)
    {
        if (!HttpMethods.IsGet(context.HttpContext.Request.Method) ||
            !await featureManager.IsEnabledAsync(FeatureFlags.ShowPrnsOnCdp) ||
            !await IsPageEnabledAsync())
        {
            return null;
        }

        // From the claims, because a first visit from a bookmark has nothing in the session yet.
        var user = context.HttpContext.User;
        var organisation = user.HasClaim(claim => claim.Type == ClaimTypes.UserData)
            ? user.GetUserData().Organisations?.FirstOrDefault()
            : null;
        if (organisation is null)
        {
            return null;
        }

        var session = await sessionManager.GetSessionAsync(context.HttpContext.Session);

        var registrationSession = session?.RegistrationSession;
        if (organisation.IsComplianceScheme() && registrationSession?.SelectedComplianceScheme is null)
        {
            var schemes = await GetSchemesAsync(organisation);

            // With several schemes there is no telling which one the address is for, so the user chooses on their
            // account home.
            if (schemes.Count > 1)
            {
                return new RedirectToActionResult(
                    nameof(ComplianceSchemeLandingController.Get),
                    nameof(ComplianceSchemeLandingController).RemoveControllerFromName(),
                    null);
            }

            if (schemes.Count == 0)
            {
                return null;
            }

            // Their only scheme. It is not saved to the session.
            registrationSession = new RegistrationSession { SelectedComplianceScheme = schemes[0] };
        }

        var isMultiYear = await featureManager.IsEnabledAsync(FeatureFlags.ShowMultiYearObligations);

        return GetCdpRedirect(
            context,
            organisation,
            registrationSession,
            isMultiYear,
            // The Azure obligations pages show the year saved in the session when the address has none.
            isMultiYear ? session?.PrnSession?.SelectedObligationYear : null);
    }

    // The redirect runs ahead of the feature gates, so a page that is switched off is left for its gate to refuse.
    private async Task<bool> IsPageEnabledAsync() =>
        await featureManager.IsEnabledAsync(FeatureFlags.ShowPrn) &&
        (page is not (CdpPage.ChooseYear or CdpPage.ComplianceRecord) ||
         await featureManager.IsEnabledAsync(FeatureFlags.ShowMultiYearObligations));

    private async Task<List<ComplianceSchemeDto>> GetSchemesAsync(Organisation organisation)
    {
        if (!organisation.Id.HasValue)
        {
            return [];
        }

        try
        {
            var schemes = await complianceSchemeService.GetOperatorComplianceSchemes(organisation.Id.Value);
            return schemes?.ToList() ?? [];
        }
        catch (Exception exception)
        {
            // The Azure page did not need this lookup before, so its failure must not stop the page loading.
            logger.LogWarning(exception, "Could not look up the compliance schemes, so the page is not redirected");
            return [];
        }
    }

    // The year the CDP page is for, from the address, or the session for an obligations page.
    private int? ResolveYear(HttpRequest request, bool isMultiYear, int? savedYear)
    {
        // The last value when the year is repeated, as the Azure pages read it.
        int? year = int.TryParse(
            request.Query["year"].LastOrDefault(),
            NumberStyles.None,
            CultureInfo.InvariantCulture,
            out var requestedYear)
            ? requestedYear
            : null;
        var currentYear = timeProvider.GetUtcNow().GetComplianceYear();
        var isPast = (int? y) => y <= ObligationYearOptions.CsocUnavailablePastYear;

        if (page is CdpPage.Obligations or CdpPage.ObligationsPerMaterial)
        {
            // The CDP obligations pages fail without a year, so one is always sent. With multi-year obligations off,
            // the Azure pages show the current year whatever past year is asked for.
            year ??= savedYear;
            if (year is null || (!isMultiYear && isPast(year)))
            {
                year = currentYear;
            }
        }

        // Nothing can be managed beyond next year, and CDP rejects it, so show the current year.
        if (year > currentYear + 1)
        {
            year = currentYear;
        }

        if (isMultiYear)
        {
            return year;
        }

        // With multi-year obligations off, the Azure PRN pages ignore the year, so a past one is not passed on.
        if (page is CdpPage.PrnList or CdpPage.Prn && isPast(year))
        {
            return null;
        }

        // The CDP download is for one year, and with multi-year obligations off the Azure pages show the current one.
        return page is CdpPage.PrnsCsv && (year is null || isPast(year)) ? currentYear : year;
    }

    private RedirectResult? GetCdpRedirect(
        ActionExecutingContext context,
        Organisation organisation,
        RegistrationSession? registrationSession,
        bool isMultiYear,
        int? savedYear)
    {
        var routeValues = context.RouteData.Values;
        var year = ResolveYear(context.HttpContext.Request, isMultiYear, savedYear);
        var material = CdpMaterialSlug.From(routeValues["material"]?.ToString());

        var showsPastYearAsRecord =
            page is CdpPage.Obligations or CdpPage.ObligationsPerMaterial or CdpPage.PrnList or CdpPage.Prn or CdpPage.PrnsCsv;

        var target = page switch
        {
            // There is nothing to manage for these years, only the compliance record.
            _ when showsPastYearAsRecord && year <= ObligationYearOptions.CsocUnavailablePastYear => CdpPage.ComplianceRecord,
            // CDP has no page for this material, so show them all.
            CdpPage.ObligationsPerMaterial when material is null => CdpPage.Obligations,
            // The CDP download is for one year and fails without it, so the user chooses one.
            CdpPage.PrnsCsv when year is null => CdpPage.ChooseYear,
            _ => page
        };

        var url = CsocHelper.GetCdpPageUrl(
            csocOptions.Value.WasteObligationsBaseAddress,
            organisation,
            registrationSession,
            target,
            year,
            material,
            routeValues["id"]?.ToString());
        return url is null ? null : new RedirectResult(url);
    }
}
