namespace FrontendSchemeRegistration.UI.Controllers;

using Application.Constants;
using Application.Options;
using Application.Services.Interfaces;
using Constants;
using EPR.Common.Authorization.Services;
using EPR.Common.Authorization.Services.Interfaces;
using Extensions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Microsoft.FeatureManagement;

[Route(PagePaths.ViewAndPayFees)]
public class FinancialServicesSupplierController(
    IUserAccountService userAccountService,
    IGraphService graphService,
    IFeatureManager featureManager,
    IOptions<ExternalUrlOptions> externalUrls,
    ILogger<FinancialServicesSupplierController> logger) : Controller
{
    private const string OrgIdsProperty = "OrgIds";

    [HttpGet]
    public async Task<IActionResult> Get()
    {
        if (await featureManager.IsEnabledAsync(FeatureFlags.EnableFssOrgIdsCheck))
        {
            try { await EnsureOrgIdsAsync(); }
            catch (Exception ex)
            {
                // fail open: never block access to invoices
                logger.LogError(ex, "FSS redirect: OrgIds check failed, redirecting anyway");
            }
        }

        return Redirect(externalUrls.Value.FinancialServicesSupplier);
    }

    private async Task EnsureOrgIdsAsync()
    {
        var account = await userAccountService.GetUserAccount();
        var user = account?.User;
        if (user is null) { logger.LogWarning("FSS redirect: no user account found"); return; }

        // same rule as UserDataCheckerMiddleware
        var expected = user.ServiceRole is null
            ? null
            : string.Join(",", user.Organisations.Select(o => o.OrganisationNumber));

        var tokenClaim = User.TryGetOrganisatonIds();
        if (Same(tokenClaim, expected))
        {
            logger.LogInformation("FSS redirect: user {UserId} token already has orgIds {OrgIds}", user.Id, tokenClaim);
            return;
        }

        var directory = await graphService.QueryUserProperty(user.Id, OrgIdsProperty);
        if (Same(directory, expected))
        {
            logger.LogInformation("FSS redirect: user {UserId} directory already correct, token stale ({Token})", user.Id, tokenClaim);
            return;
        }

        logger.LogInformation("FSS redirect: patching OrgIds for user {UserId}: token '{Token}', directory '{Dir}', expected '{Expected}', graphEnabled {Enabled}",
            user.Id, tokenClaim, directory, expected, graphService is not NullGraphService);
        await graphService.PatchUserProperty(user.Id, OrgIdsProperty, expected);
    }

    private static bool Same(string? a, string? b)
    {
        static HashSet<string> Parse(string? v) =>
            (v ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToHashSet();
        return Parse(a).SetEquals(Parse(b));
    }
}