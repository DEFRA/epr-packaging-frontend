namespace FrontendSchemeRegistration.UI.UnitTests.Controllers.Prns;

using System.Reflection;
using FluentAssertions;
using FrontendSchemeRegistration.Application.Constants;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using UI.Attributes.ActionFilters;
using UI.Controllers.Prns;
using UI.Helpers;

[TestFixture]
public class CdpRedirectRouteMapTests
{
    private static readonly Dictionary<string, CdpPage?> ExpectedGetRoutes = new()
    {
        [PagePaths.Prns.ObligationsHome] = CdpPage.Obligations,
        [PagePaths.Prns.ObligationPerMaterial + "/{material}"] = CdpPage.ObligationsPerMaterial,
        [PagePaths.Prns.ChooseYear] = CdpPage.ChooseYear,
        [PagePaths.Prns.ComplianceCertificate] = CdpPage.ComplianceRecord,
        // The PRN and PERN search stays on Azure, because CDP links to it.
        [PagePaths.Prns.Search] = null,
        [PagePaths.Prns.ShowAwaitingAcceptance] = CdpPage.PrnList,
        [PagePaths.Prns.DownloadAllPRNsAndPERNs] = CdpPage.PrnsCsv,
        [PagePaths.Prns.ShowSelected + "/{id:guid}"] = CdpPage.Prn,
        [PagePaths.Prns.DownloadSelectedPRNPdf + "/{id:guid}"] = CdpPage.Prn,
        [PagePaths.Prns.AskToChooseAcceptanceYear + "/{id:guid}"] = CdpPage.Prn,
        [PagePaths.Prns.AskToAccept + "/{id:guid}"] = CdpPage.Prn,
        [PagePaths.Prns.Accepted + "/{id:guid}"] = CdpPage.Prn,
        [PagePaths.Prns.DownloadAcceptedPRNPdf + "/{id:guid}"] = CdpPage.Prn,
        [PagePaths.Prns.AskToReject + "/{id:guid}"] = CdpPage.Prn,
        [PagePaths.Prns.Rejected + "/{id:guid}"] = CdpPage.Prn,
        [PagePaths.Prns.DownloadRejectedPRNPdf + "/{id:guid}"] = CdpPage.Prn,
        [PagePaths.Prns.ConfirmAccept] = CdpPage.PrnList,
        [PagePaths.Prns.ConfirmReject] = CdpPage.PrnList,
        [PagePaths.Prns.BeforeAskToAcceptMany] = CdpPage.PrnList,
        [PagePaths.Prns.AskToAcceptMany + "/{id?}"] = CdpPage.PrnList,
        [PagePaths.Prns.ConfirmAcceptMany] = CdpPage.PrnList,
        [PagePaths.Prns.AcceptedMany] = CdpPage.PrnList
    };

    private static IEnumerable<(string Route, MethodInfo Action)> GetActions() =>
        new[] { typeof(PrnsObligationController), typeof(PrnsController), typeof(PrnsAcceptController), typeof(PrnsRejectController) }
            .SelectMany(controller => controller.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            .Where(action => action.GetCustomAttributes<HttpGetAttribute>().Any())
            .Select(action => (Route: action.GetCustomAttribute<RouteAttribute>()!.Template, Action: action));

    [Test]
    public void EveryPrnAndObligationsPageLoad_RedirectsOnlyWhereExpected()
    {
        var actual = GetActions().ToDictionary(
            x => x.Route,
            // Nullable, so that an action with no redirect doesn't read as the first CdpPage value.
            x => x.Action.GetCustomAttributes<RedirectToCdpAttribute>().Select(a => (CdpPage?)(CdpPage)a.Arguments![0]).SingleOrDefault());

        actual.Keys.Should().BeEquivalentTo(ExpectedGetRoutes.Keys);
        foreach (var (route, page) in ExpectedGetRoutes)
        {
            actual[route].Should().Be(page, $"the {route} page load should redirect to {page?.ToString() ?? "nowhere"}");
        }
    }
}
