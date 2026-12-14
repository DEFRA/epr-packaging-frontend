using EPR.Common.Authorization.Sessions;
using FrontendSchemeRegistration.Application.Constants;
using FrontendSchemeRegistration.UI.Attributes.ActionFilters;
using FrontendSchemeRegistration.UI.Helpers;
using FrontendSchemeRegistration.UI.Constants;
using FrontendSchemeRegistration.UI.Controllers.ControllerExtensions;
using FrontendSchemeRegistration.UI.Services.Interfaces;
using FrontendSchemeRegistration.UI.Sessions;
using FrontendSchemeRegistration.UI.ViewModels.Prns;
using Microsoft.AspNetCore.Mvc;
using Microsoft.FeatureManagement;
using Microsoft.FeatureManagement.Mvc;

namespace FrontendSchemeRegistration.UI.Controllers.Prns
{
    [FeatureGate(FeatureFlags.ShowPrn)]
    [ServiceFilter(typeof(ComplianceSchemeIdHttpContextFilterAttribute))]
    public class PrnsAcceptController : Controller
    {
        private readonly IPrnService _prnService;
        private readonly ISessionManager<FrontendSchemeRegistrationSession> _sessionManager;
        private readonly IDownloadPrnService _downloadPrnService;
        private readonly IFeatureManager _featureManager;
        private const string NoPrnsSelected = "NoPrnsSelected";

        public PrnsAcceptController(
            IPrnService prnService,
            ISessionManager<FrontendSchemeRegistrationSession> sessionManager,
            IDownloadPrnService downloadPrnService,
            IFeatureManager featureManager)
        {
            _prnService = prnService;
            _sessionManager = sessionManager;
            _downloadPrnService = downloadPrnService;
            _featureManager = featureManager;
        }

        // Note steps 1 and 2 are in the PrnsController
        // Choose obligation year for December Waste PRNs with a two-year choice
        [HttpGet]
        [RedirectToCdp(CdpPage.Prn)]
        [Route(PagePaths.Prns.AskToChooseAcceptanceYear + "/{id:guid}")]
        [RequestedObligationYear]
        public async Task<IActionResult> ChooseAcceptanceYear(Guid id)
        {
            if (!await _featureManager.IsEnabledAsync(FeatureFlags.ShowMultiYearObligations))
            {
                return RedirectToAction(nameof(AcceptSinglePrn), new { id });
            }

            var prn = await _prnService.GetPrnByExternalIdAsync(id);
            if (prn is null || !prn.IsStatusEditable || !prn.HasChoiceOfAcceptanceYear)
            {
                return RedirectToAction(nameof(AcceptSinglePrn), new { id });
            }

            var session = await _sessionManager.GetSessionAsync(HttpContext.Session) ?? new FrontendSchemeRegistrationSession();
            var selectedYear = session.PrnSession.SelectedAcceptanceYearPrnId == id
                ? session.PrnSession.SelectedAcceptanceYear
                : null;

            ViewBag.BackLinkToDisplay = Url.Content($"~/{PagePaths.Prns.ShowSelected}/{id}");

            return View(new ChooseAcceptanceYearViewModel
            {
                ExternalId = prn.ExternalId,
                IsPrn = prn.IsPrn,
                AvailableAcceptanceYears = prn.AvailableAcceptanceYears,
                SelectedYear = selectedYear
            });
        }

        [HttpPost]
        [Route(PagePaths.Prns.AskToChooseAcceptanceYear + "/{id:guid}")]
        public async Task<IActionResult> ChooseAcceptanceYear(Guid id, ChooseAcceptanceYearViewModel model)
        {
            if (!await _featureManager.IsEnabledAsync(FeatureFlags.ShowMultiYearObligations))
            {
                return RedirectToAction(nameof(AcceptSinglePrn), await RedirectToCdpFilter.AfterSubmitAsync(_featureManager, new { id }));
            }

            var prn = await _prnService.GetPrnByExternalIdAsync(id);
            if (prn is null || !prn.IsStatusEditable || !prn.HasChoiceOfAcceptanceYear)
            {
                return RedirectToAction(nameof(AcceptSinglePrn), await RedirectToCdpFilter.AfterSubmitAsync(_featureManager, new { id }));
            }

            model.ExternalId = prn.ExternalId;
            model.IsPrn = prn.IsPrn;
            model.AvailableAcceptanceYears = prn.AvailableAcceptanceYears;

            if (model.SelectedYear is null || !prn.AvailableAcceptanceYears.Contains(model.SelectedYear.Value))
            {
                ModelState.Remove(nameof(model.SelectedYear));
                ModelState.AddModelError(nameof(model.SelectedYear), "select_a_year");
            }

            if (!ModelState.IsValid)
            {
                ViewBag.BackLinkToDisplay = Url.Content($"~/{PagePaths.Prns.ShowSelected}/{id}");

                return View(model);
            }

            var session = await _sessionManager.GetSessionAsync(HttpContext.Session) ?? new FrontendSchemeRegistrationSession();
            session.PrnSession.SelectedAcceptanceYearPrnId = id;
            session.PrnSession.SelectedAcceptanceYear = model.SelectedYear;
            await _sessionManager.SaveSessionAsync(HttpContext.Session, session);

            return RedirectToAction(nameof(AcceptSinglePrn), await RedirectToCdpFilter.AfterSubmitAsync(_featureManager, new { id }));
        }

        // Accept single Prn. Step 3 of 5, are you sure?
        [HttpGet]
        [RedirectToCdp(CdpPage.Prn)]
        [Route(PagePaths.Prns.AskToAccept + "/{id:guid}")]
        [RequestedObligationYear]
        public async Task<IActionResult> AcceptSinglePrn(Guid id)
        {
            var prn = await _prnService.GetPrnByExternalIdAsync(id);

            if (prn is not null
                && await _featureManager.IsEnabledAsync(FeatureFlags.ShowMultiYearObligations)
                && prn.IsStatusEditable
                && prn.HasChoiceOfAcceptanceYear)
            {
                var session = await _sessionManager.GetSessionAsync(HttpContext.Session) ?? new FrontendSchemeRegistrationSession();
                var hasChosenYear = session.PrnSession.SelectedAcceptanceYearPrnId == id
                    && session.PrnSession.SelectedAcceptanceYear is not null
                    && prn.AvailableAcceptanceYears.Contains(session.PrnSession.SelectedAcceptanceYear.Value);

                if (!hasChosenYear)
                {
                    return RedirectToAction(nameof(ChooseAcceptanceYear), new { id });
                }

                prn.SelectedAcceptanceYear = session.PrnSession.SelectedAcceptanceYear;

                // Back returns to the year question (with the previous choice selected) so the year can be changed
                ViewBag.BackLinkToDisplay = Url.Content($"~/{PagePaths.Prns.AskToChooseAcceptanceYear}/{id}");
            }

            return View("AcceptSinglePrn", prn);
        }

        // Unexpected hit, assume user has timed out and been redirected here after relogin
        [HttpGet]
        [RedirectToCdp(CdpPage.PrnList)]
        [Route(PagePaths.Prns.ConfirmAccept)]
        [RequestedObligationYear]
        public async Task<ActionResult> ConfirmAcceptSinglePrnPassThrough()
        {
            return RedirectToAction(nameof(PrnsController.SelectMultiplePrns), nameof(PrnsController).RemoveControllerFromName());
        }

        // Accept single Prn. Step 4 of 5, update PRN to accepted
        [HttpPost]
        [Route(PagePaths.Prns.ConfirmAccept)]
        public async Task<ActionResult> ConfirmAcceptSinglePrnPassThrough(PrnViewModel model)
        {
            // Re-check the PRN: it may have expired or changed since the confirmation page was shown
            var prn = await _prnService.GetPrnByExternalIdAsync(model.ExternalId);
            if (prn is null || !prn.IsStatusEditable)
            {
                return RedirectToAction(nameof(PrnsController.SelectSinglePrn), nameof(PrnsController).RemoveControllerFromName(), await RedirectToCdpFilter.AfterSubmitAsync(_featureManager, new { id = model.ExternalId }));
            }

            string? obligationYear = null;
            var session = await _sessionManager.GetSessionAsync(HttpContext.Session);
            if (await _featureManager.IsEnabledAsync(FeatureFlags.ShowMultiYearObligations) && prn.HasChoiceOfAcceptanceYear)
            {
                var selectedYear = session?.PrnSession.SelectedAcceptanceYearPrnId == model.ExternalId
                    ? session.PrnSession.SelectedAcceptanceYear
                    : null;

                if (selectedYear is null || !prn.AvailableAcceptanceYears.Contains(selectedYear.Value))
                {
                    return RedirectToAction(nameof(ChooseAcceptanceYear), await RedirectToCdpFilter.AfterSubmitAsync(_featureManager, new { id = model.ExternalId }));
                }

                obligationYear = selectedYear.Value.ToString();
            }

            await _prnService.AcceptPrnAsync(model.ExternalId, obligationYear);

            if (session is not null
                && session.PrnSession.SelectedAcceptanceYearPrnId == model.ExternalId)
            {
                session.PrnSession.SelectedAcceptanceYearPrnId = null;
                session.PrnSession.SelectedAcceptanceYear = null;
                await _sessionManager.SaveSessionAsync(HttpContext.Session, session);
            }

            return RedirectToAction(nameof(AcceptedPrn), nameof(PrnsAcceptController).RemoveControllerFromName(), await RedirectToCdpFilter.AfterSubmitAsync(_featureManager, new { id = model.ExternalId }));
        }

        // Accept single Prn. Step 5 of 5, show updated PRN details following acceptance
        [HttpGet]
        [RedirectToCdp(CdpPage.Prn)]
        [Route(PagePaths.Prns.Accepted + "/{id:guid}")]
        [RequestedObligationYear]
        public async Task<IActionResult> AcceptedPrn(Guid id)
        {
            var model = await _prnService.GetPrnByExternalIdAsync(id);

            if (model == null || !model.ApprovalStatus.EndsWith(PrnStatus.Accepted))
            {
                return RedirectToAction(nameof(PrnsObligationController.ObligationsHome), nameof(PrnsObligationController).RemoveControllerFromName());
            }

            return View(model);
        }

        [HttpGet]
        [RedirectToCdp(CdpPage.Prn)]
        [Route(PagePaths.Prns.DownloadAcceptedPRNPdf + "/{id:guid}")]
        public async Task<IActionResult> DownloadPrn(Guid id)
        {
            var actionContext = new ActionContext(HttpContext, RouteData, ControllerContext.ActionDescriptor, ModelState);
            return await _downloadPrnService.DownloadPrnAsync(id, "AcceptedPrn", actionContext);
        }

        // Note step 1 is in the PrnsController
        // Unexpected hit, assume user has timed out and been redirected here after relogin
        [HttpGet]
        [RedirectToCdp(CdpPage.PrnList)]
        [Route(PagePaths.Prns.BeforeAskToAcceptMany)]
        [RequestedObligationYear]
        public async Task<ActionResult> AcceptMultiplePrnsPassThrough()
        {
            return RedirectToAction(nameof(PrnsController.SelectMultiplePrns), nameof(PrnsController).RemoveControllerFromName());
        }

        // Accept multiple Prns. Step 2 of 5 remember chosen PRN ids
        [HttpPost]
        [Route(PagePaths.Prns.BeforeAskToAcceptMany)]
        public async Task<ActionResult> AcceptMultiplePrnsPassThrough(PrnListViewModel model)
        {
            var selectedPrns = model.Prns.Where(x => x.IsSelected)
                            .Concat(model.PreviousSelectedPrns.Where(x => x.IsSelected))
                            .DistinctBy(x => x.ExternalId).ToList();

            if (selectedPrns.Count != 0)
            {
                var session = await _sessionManager.GetSessionAsync(HttpContext.Session) ?? new FrontendSchemeRegistrationSession();
                var selectedYear = session.PrnSession?.SelectedObligationYear;
                session.PrnSession = new PrnSession { SelectedObligationYear = selectedYear };
                session.PrnSession.SelectedPrnIds = selectedPrns.Select(x => x.ExternalId).ToList();
                session.PrnSession.InitialNoteTypes = model.GetPluralNoteType(selectedPrns);
                await _sessionManager.SaveSessionAsync(HttpContext.Session, session);

                return RedirectToAction(nameof(AcceptMultiplePrns), await RedirectToCdpFilter.AfterSubmitAsync(_featureManager));
            }
            TempData[NoPrnsSelected] = "select_one_or_more_prns_or_perns_to_accept_them";
            return RedirectToAction(
                nameof(PrnsController.SelectMultiplePrns),
                nameof(PrnsController).RemoveControllerFromName(),
                await RedirectToCdpFilter.AfterSubmitAsync(_featureManager, new SearchPrnsViewModel { FilterBy = model.FilterBy, SortBy = model.SortBy }));
        }

        // Accept multiple Prns. Step 3 of 5 display chosen PRNs with option to deselect
        [HttpGet]
        [RedirectToCdp(CdpPage.PrnList)]
        [Route(PagePaths.Prns.AskToAcceptMany + "/{id?}")]
        [RequestedObligationYear]
        public async Task<ActionResult> AcceptMultiplePrns(Guid id)
        {
            var session = await _sessionManager.GetSessionAsync(HttpContext.Session) ?? new FrontendSchemeRegistrationSession();
            List<Guid> selectedPrnIds = session.PrnSession.SelectedPrnIds;
            ViewBag.StartNoteTypes = session.PrnSession.InitialNoteTypes;
            PrnListViewModel viewModel = await _prnService.GetPrnsAwaitingAcceptanceAsync();

            if (id != Guid.Empty)
            {
                var removedPrn = viewModel.Prns.First(x => x.ExternalId == id);
                viewModel.RemovedPrn = new RemovedPrn(removedPrn.PrnOrPernNumber, removedPrn.IsPrn);

                selectedPrnIds.Remove(id);
                session.PrnSession.SelectedPrnIds = selectedPrnIds.ToList();
                await _sessionManager.SaveSessionAsync(HttpContext.Session, session);
            }

            var isMultiYearObligationsEnabled = await _featureManager.IsEnabledAsync(FeatureFlags.ShowMultiYearObligations);
            var selectedPrns = viewModel?.Prns?
                .Where(x => selectedPrnIds.Contains(x.ExternalId) && x.CanAcceptWithoutChoosingYear(isMultiYearObligationsEnabled))
                .OrderBy(x => x.Material).ThenByDescending(x => x.DateIssued);
            if (selectedPrns != null)
            {
                viewModel.Prns = selectedPrns.ToList();
            }

            ViewBag.BackLinkToDisplay = Url.Content($"~/{PagePaths.Prns.ShowAwaitingAcceptance}");

            return View(viewModel);
        }

        // Unexpected hit, assume user has timed out and been redirected here after relogin
        [HttpGet]
        [RedirectToCdp(CdpPage.PrnList)]
        [Route(PagePaths.Prns.ConfirmAcceptMany)]
        [RequestedObligationYear]
        public async Task<ActionResult> ConfirmAcceptMultiplePrnsPassThrough()
        {
            return RedirectToAction(nameof(PrnsController.SelectMultiplePrns), nameof(PrnsController).RemoveControllerFromName());
        }

        // Accept multiple Prns. Step 4 of 5 update PRNs to accepted
        [HttpPost]
        [Route(PagePaths.Prns.ConfirmAcceptMany)]
        public async Task<ActionResult> ConfirmAcceptMultiplePrnsPassThrough(PrnListViewModel model)
        {
            // Only accept PRNs that are still editable and don't need a year choosing - the posted list may be stale or tampered with
            var postedPrnIds = model.Prns.Select(x => x.ExternalId).ToHashSet();
            var isMultiYearObligationsEnabled = await _featureManager.IsEnabledAsync(FeatureFlags.ShowMultiYearObligations);
            var awaitingAcceptance = await _prnService.GetPrnsAwaitingAcceptanceAsync();
            var selectedPrnIds = awaitingAcceptance.Prns
                .Where(x => postedPrnIds.Contains(x.ExternalId) && x.CanAcceptWithoutChoosingYear(isMultiYearObligationsEnabled))
                .Select(x => x.ExternalId)
                .ToArray();

            if (selectedPrnIds.Length == 0)
            {
                return RedirectToAction(
                    nameof(PrnsController.SelectMultiplePrns),
                    nameof(PrnsController).RemoveControllerFromName(),
                    await RedirectToCdpFilter.AfterSubmitAsync(_featureManager));
            }

            await _prnService.AcceptPrnsAsync(selectedPrnIds);

            // The summary page reports on the PRNs accepted by this request, which may be fewer than those originally selected
            var session = await _sessionManager.GetSessionAsync(HttpContext.Session) ?? new FrontendSchemeRegistrationSession();
            session.PrnSession.SelectedPrnIds = selectedPrnIds.ToList();
            await _sessionManager.SaveSessionAsync(HttpContext.Session, session);

            return RedirectToAction(
                nameof(AcceptedPrns),
                await RedirectToCdpFilter.AfterSubmitAsync(_featureManager, marker: RedirectToCdpFilter.AfterBulkAcceptQuery));
        }

        // Accept multiple Prns. Step 5 of 5 display newly accepted PRN summary details
        [HttpGet]
        [RedirectToCdp(CdpPage.PrnList)]
        [Route(PagePaths.Prns.AcceptedMany)]
        [RequestedObligationYear]
        public async Task<IActionResult> AcceptedPrns()
        {
            var session = await _sessionManager.GetSessionAsync(HttpContext.Session) ?? new FrontendSchemeRegistrationSession();
            List<Guid> selectedPrnIds = session.PrnSession.SelectedPrnIds;

            var viewModel = await _prnService.GetAllAcceptedPrnsAsync();
            var justUpdatedPrns = viewModel.Prns?.Where(x => selectedPrnIds.Contains(x.ExternalId)).ToList();

            // Notes can be selected and never accepted, which leaves nothing to confirm
            if (justUpdatedPrns is not { Count: > 0 })
            {
                return RedirectToAction(
                    nameof(PrnsController.SelectMultiplePrns),
                    nameof(PrnsController).RemoveControllerFromName(),
                    await RedirectToCdpFilter.AfterSubmitAsync(_featureManager));
            }

            var obligationYearsCsv = string.Join(",", justUpdatedPrns.Select(x => x.ObligationYear).Distinct());

            var summaryModel = new AcceptedPrnsModel()
            {
                NoteTypes = viewModel.GetNoteType(justUpdatedPrns),
                ObligationYears = obligationYearsCsv,
                Count = justUpdatedPrns.Count,
                Details = justUpdatedPrns
                            .GroupBy(x => x.MaterialGroup)
                            .Select(x => new AcceptedDetails(x.Key, x.Sum(t => t.Tonnage)))
                            .ToList()
            };

            return View(summaryModel);
        }
    }
}
