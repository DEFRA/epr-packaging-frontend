using FrontendSchemeRegistration.Application.Constants;
using FrontendSchemeRegistration.UI.Attributes.ActionFilters;
using FrontendSchemeRegistration.UI.Helpers;
using FrontendSchemeRegistration.UI.Constants;
using FrontendSchemeRegistration.UI.Controllers.ControllerExtensions;
using FrontendSchemeRegistration.UI.Services.Interfaces;
using FrontendSchemeRegistration.UI.ViewModels.Prns;
using Microsoft.AspNetCore.Mvc;
using Microsoft.FeatureManagement;
using Microsoft.FeatureManagement.Mvc;

namespace FrontendSchemeRegistration.UI.Controllers.Prns
{
    [FeatureGate(FeatureFlags.ShowPrn)]
    [ServiceFilter(typeof(ComplianceSchemeIdHttpContextFilterAttribute))]
    public class PrnsRejectController : Controller
    {
        private readonly IPrnService _prnService;
        private readonly IDownloadPrnService _downloadPrnService;
        private readonly IFeatureManager _featureManager;

        public PrnsRejectController(IPrnService prnService, IDownloadPrnService downloadPrnService, IFeatureManager featureManager)
        {
            _featureManager = featureManager;
            _prnService = prnService;
            _downloadPrnService = downloadPrnService;
        }

        // Reject single Prn. Step 3 of 5, are you sure?
        [HttpGet]
        [RedirectToCdp(CdpPage.Prn)]
        [Route(PagePaths.Prns.AskToReject + "/{id:guid}")]
        [RequestedObligationYear]
        public async Task<IActionResult> RejectSinglePrn(Guid id)
        {
            var prn = await _prnService.GetPrnByExternalIdAsync(id);

            return View("RejectSinglePrn", prn);
        }

        // Unexpected hit, assume user has timed out and been redirected here after relogin
        [HttpGet]
        [RedirectToCdp(CdpPage.PrnList)]
        [Route(PagePaths.Prns.ConfirmReject)]
        [RequestedObligationYear]
        public async Task<ActionResult> ConfirmRejectSinglePrnPassThrough()
        {
            return RedirectToAction(nameof(PrnsController.SelectMultiplePrns), nameof(PrnsController).RemoveControllerFromName());
        }

        // Reject single Prn. Step 4 of 5 update PRN to rejected
        [HttpPost]
        [Route(PagePaths.Prns.ConfirmReject)]
        public async Task<ActionResult> ConfirmRejectSinglePrnPassThrough(PrnViewModel model)
        {
            await _prnService.RejectPrnAsync(model.ExternalId);

            return RedirectToAction(nameof(PrnsRejectController.RejectedPrn), nameof(PrnsRejectController).RemoveControllerFromName(), await RedirectToCdpFilter.AfterSubmitAsync(_featureManager, new { id = model.ExternalId }));
        }

        // Reject single Prn. Step 5 of 5 show updated PRN details following rejection
        [HttpGet]
        [RedirectToCdp(CdpPage.Prn)]
        [Route(PagePaths.Prns.Rejected + "/{id:guid}")]
        [RequestedObligationYear]
        public async Task<IActionResult> RejectedPrn(Guid id)
        {
            var model = await _prnService.GetPrnByExternalIdAsync(id);

            if (model == null || !model.ApprovalStatus.Equals(PrnStatus.Rejected))
            {
                return RedirectToAction(nameof(PrnsObligationController.ObligationsHome), nameof(PrnsObligationController).RemoveControllerFromName());
            }

            return View(model);
        }

        [HttpGet]
        [RedirectToCdp(CdpPage.Prn)]
        [Route(PagePaths.Prns.DownloadRejectedPRNPdf + "/{id:guid}")]
        public async Task<IActionResult> DownloadPrn(Guid id)
        {
            var actionContext = new ActionContext(HttpContext, RouteData, ControllerContext.ActionDescriptor, ModelState);
            return await _downloadPrnService.DownloadPrnAsync(id, "RejectedPrn", actionContext);
        }
    }
}
