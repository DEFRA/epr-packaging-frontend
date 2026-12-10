namespace FrontendSchemeRegistration.UI.Attributes.ActionFilters;

using System.Globalization;
using System.Security.Claims;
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
using FrontendSchemeRegistration.UI.Extensions;
using FrontendSchemeRegistration.UI.Helpers;
using FrontendSchemeRegistration.UI.Sessions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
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
    IOptions<CsocOptions> csocOptions) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var redirect = await GetRedirectAsync(context);
        if (redirect is null)
        {
            await next();
            return;
        }

        context.Result = redirect;
    }

    private async Task<IActionResult?> GetRedirectAsync(ActionExecutingContext context)
    {
        if (!HttpMethods.IsGet(context.HttpContext.Request.Method) ||
            !await featureManager.IsEnabledAsync(FeatureFlags.RedirectPrnPagesToCdp))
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

        return GetCdpRedirect(context, organisation, registrationSession);
    }

    private async Task<List<ComplianceSchemeDto>> GetSchemesAsync(Organisation organisation)
    {
        if (!organisation.Id.HasValue)
        {
            return [];
        }

        var schemes = await complianceSchemeService.GetOperatorComplianceSchemes(organisation.Id.Value);
        return schemes?.ToList() ?? [];
    }

    private RedirectResult? GetCdpRedirect(
        ActionExecutingContext context,
        Organisation organisation,
        RegistrationSession? registrationSession)
    {
        var routeValues = context.RouteData.Values;
        // The last value when the year is repeated, as the Azure pages read it.
        int? year = int.TryParse(
            context.HttpContext.Request.Query["year"].LastOrDefault(),
            NumberStyles.None,
            CultureInfo.InvariantCulture,
            out var requestedYear)
            ? requestedYear
            : null;

        var target = page switch
        {
            // There are no obligations to show for these years, only the compliance record.
            CdpPage.Obligations or CdpPage.ObligationsPerMaterial
                when year <= ObligationYearOptions.CsocUnavailablePastYear => CdpPage.ComplianceRecord,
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
            routeValues["material"]?.ToString(),
            routeValues["id"]?.ToString(),
            target == CdpPage.PrnList ? CdpPrnListQuery.From(context.HttpContext.Request.Query) : null);
        return url is null ? null : new RedirectResult(url);
    }
}
