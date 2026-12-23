using FrontendSchemeRegistration.Application.Constants;
using FrontendSchemeRegistration.UI.Attributes.ActionFilters;
using FrontendSchemeRegistration.UI.Constants;
using FrontendSchemeRegistration.UI.Helpers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.FeatureManagement.Mvc;

namespace FrontendSchemeRegistration.UI.Controllers.Prns;

/// <summary>
///     The addresses of the Azure obligations and PRN pages, which now live on the Waste Obligations service. A page
///     load is redirected there by <see cref="RedirectToCdpAttribute" />, so that an old link or bookmark opens the
///     current page. What the redirect cannot place (a form sent from a page that was already open, a user with no
///     organisation, no compliance scheme or no Waste Obligations address) goes to the account home.
/// </summary>
[FeatureGate(FeatureFlags.ShowPrn)]
public class PrnsRedirectController : Controller
{
    [HttpGet]
    [HttpPost]
    [RedirectToCdp(CdpPage.Prn)]
    [Route(PagePaths.Prns.AskToChooseAcceptanceYear + "/{id:guid}")]
    public IActionResult ChooseAcceptanceYear() => Home();

    [HttpGet]
    [RedirectToCdp(CdpPage.Prn)]
    [Route(PagePaths.Prns.AskToAccept + "/{id:guid}")]
    public IActionResult AcceptSinglePrn() => Home();

    [HttpGet]
    [HttpPost]
    [RedirectToCdp(CdpPage.PrnList)]
    [Route(PagePaths.Prns.ConfirmAccept)]
    public IActionResult ConfirmAcceptSinglePrn() => Home();

    [HttpGet]
    [RedirectToCdp(CdpPage.Prn)]
    [Route(PagePaths.Prns.Accepted + "/{id:guid}")]
    public IActionResult AcceptedPrn() => Home();

    [HttpGet]
    [RedirectToCdp(CdpPage.Prn)]
    [Route(PagePaths.Prns.DownloadAcceptedPRNPdf + "/{id:guid}")]
    public IActionResult DownloadAcceptedPrn() => Home();

    [HttpGet]
    [HttpPost]
    [RedirectToCdp(CdpPage.PrnList)]
    [Route(PagePaths.Prns.BeforeAskToAcceptMany)]
    public IActionResult AcceptMultiplePrns() => Home();

    [HttpGet]
    [RedirectToCdp(CdpPage.PrnList)]
    [Route(PagePaths.Prns.AskToAcceptMany + "/{id?}")]
    public IActionResult AskToAcceptMultiplePrns() => Home();

    [HttpGet]
    [HttpPost]
    [RedirectToCdp(CdpPage.PrnList)]
    [Route(PagePaths.Prns.ConfirmAcceptMany)]
    public IActionResult ConfirmAcceptMultiplePrns() => Home();

    [HttpGet]
    [RedirectToCdp(CdpPage.PrnList)]
    [Route(PagePaths.Prns.AcceptedMany)]
    public IActionResult AcceptedPrns() => Home();

    [HttpGet]
    [HttpPost]
    [RedirectToCdp(CdpPage.PrnList)]
    [Route(PagePaths.Prns.ShowAwaitingAcceptance)]
    public IActionResult SelectMultiplePrns() => Home();

    [HttpGet]
    [RedirectToCdp(CdpPage.Prn)]
    [Route(PagePaths.Prns.ShowSelected + "/{id:guid}")]
    public IActionResult SelectSinglePrn() => Home();

    [HttpGet]
    [RedirectToCdp(CdpPage.Prn)]
    [Route(PagePaths.Prns.DownloadSelectedPRNPdf + "/{id:guid}")]
    public IActionResult DownloadPrn() => Home();

    [HttpGet]
    [RedirectToCdp(CdpPage.PrnsCsv)]
    [Route(PagePaths.Prns.DownloadAllPRNsAndPERNs)]
    public IActionResult DownloadPrnsToCsv() => Home();

    [HttpGet]
    [RedirectToCdp(CdpPage.Prn)]
    [Route(PagePaths.Prns.AskToReject + "/{id:guid}")]
    public IActionResult RejectSinglePrn() => Home();

    [HttpGet]
    [HttpPost]
    [RedirectToCdp(CdpPage.PrnList)]
    [Route(PagePaths.Prns.ConfirmReject)]
    public IActionResult ConfirmRejectSinglePrn() => Home();

    [HttpGet]
    [RedirectToCdp(CdpPage.Prn)]
    [Route(PagePaths.Prns.Rejected + "/{id:guid}")]
    public IActionResult RejectedPrn() => Home();

    [HttpGet]
    [RedirectToCdp(CdpPage.Prn)]
    [Route(PagePaths.Prns.DownloadRejectedPRNPdf + "/{id:guid}")]
    public IActionResult DownloadRejectedPrn() => Home();

    [HttpGet]
    [RedirectToCdp(CdpPage.Obligations)]
    [Route(PagePaths.Prns.ObligationsHome)]
    public IActionResult ObligationsHome() => Home();

    [HttpGet]
    [RedirectToCdp(CdpPage.ObligationsPerMaterial)]
    [Route(PagePaths.Prns.ObligationPerMaterial + "/{material}")]
    public IActionResult ObligationPerMaterial() => Home();

    [HttpGet]
    [HttpPost]
    [RedirectToCdp(CdpPage.ChooseYear)]
    [Route(PagePaths.Prns.ChooseYear)]
    [FeatureGate(FeatureFlags.ShowMultiYearObligations)]
    public IActionResult ChooseYear() => Home();

    [HttpGet]
    [RedirectToCdp(CdpPage.ComplianceRecord)]
    [Route(PagePaths.Prns.ComplianceCertificate)]
    [FeatureGate(FeatureFlags.ShowMultiYearObligations)]
    public IActionResult ComplianceCertificate() => Home();

    private RedirectResult Home() => Redirect($"~{PagePaths.Root}");
}
