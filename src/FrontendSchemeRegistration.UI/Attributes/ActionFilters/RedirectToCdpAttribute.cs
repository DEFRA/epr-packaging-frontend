namespace FrontendSchemeRegistration.UI.Attributes.ActionFilters;

using System.Globalization;
using System.Security.Claims;
using EPR.Common.Authorization.Models;
using EPR.Common.Authorization.Sessions;
using FrontendSchemeRegistration.Application.Constants;
using FrontendSchemeRegistration.Application.Extensions;
using FrontendSchemeRegistration.Application.Options;
using FrontendSchemeRegistration.Application.Services.Interfaces;
using FrontendSchemeRegistration.UI.Extensions;
using FrontendSchemeRegistration.UI.Helpers;
using FrontendSchemeRegistration.UI.Sessions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;

/// <summary>
///     Redirects a page load of an Azure obligations or PRN page to the matching page on the Waste Obligations service,
///     so that an old link opens the current page. Runs before the filters that change the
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
    IOptions<CsocOptions> csocOptions,
    TimeProvider timeProvider) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var url = await GetCdpUrlAsync(context);
        if (url is null)
        {
            await next();
            return;
        }

        context.Result = new RedirectResult(url);
    }

    private async Task<string?> GetCdpUrlAsync(ActionExecutingContext context)
    {
        if (!HttpMethods.IsGet(context.HttpContext.Request.Method))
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
            registrationSession = await GetDefaultSchemeAsync(organisation);
            if (registrationSession is null)
            {
                return null;
            }
        }

        var routeValues = context.RouteData.Values;
        int? year = int.TryParse(
            context.HttpContext.Request.Query["year"],
            NumberStyles.None,
            CultureInfo.InvariantCulture,
            out var requestedYear)
            ? requestedYear
            : null;

        // The CDP download is for one year and fails without it.
        if (page == CdpPage.PrnsCsv)
        {
            year ??= timeProvider.GetUtcNow().GetComplianceYear();
        }

        return CsocHelper.GetCdpPageUrl(
            csocOptions.Value.WasteObligationsBaseAddress,
            organisation,
            registrationSession,
            page,
            year,
            routeValues["material"]?.ToString(),
            routeValues["id"]?.ToString(),
            page == CdpPage.PrnList ? CdpPrnListQuery.From(context.HttpContext.Request.Query) : null);
    }

    // A compliance scheme's address needs a scheme. Before the user has chosen one, use the one their account home
    // starts on. It is not saved to the session.
    private async Task<RegistrationSession?> GetDefaultSchemeAsync(Organisation organisation)
    {
        if (!organisation.Id.HasValue)
        {
            return null;
        }

        var schemes = await complianceSchemeService.GetOperatorComplianceSchemes(organisation.Id.Value);
        var scheme = schemes?.FirstOrDefault();
        return scheme is null ? null : new RegistrationSession { SelectedComplianceScheme = scheme };
    }
}
