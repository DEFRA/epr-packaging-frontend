using FrontendSchemeRegistration.Application.Constants;
using FrontendSchemeRegistration.Application.Enums;
using System.Diagnostics.CodeAnalysis;

namespace FrontendSchemeRegistration.UI.ViewModels.Prns;

[ExcludeFromCodeCoverage]
public class PrnObligationViewModel
{
    public string OrganisationRole { get; set; }
    public string OrganisationName { get; set; }
    public int? NationId { get; set; }

    /// <summary>
    /// Obligation year
    /// </summary>
    public int ComplianceYear { get; set; }

    public int DeadlineYear => ComplianceYear + 1;
    public int NumberOfPrnsAwaitingAcceptance { get; set; }

    /// <summary>
    ///     Accept-or-reject list. With ShowPrnsOnCdp on, opening it redirects to EPR Next Gen.
    /// </summary>
    public string AcceptRejectPrnsHref => PagePaths.Prns.ShowAwaitingAcceptance;

    /// <summary>
    ///     True when the user has a December Waste PRN, awaiting acceptance, that currently offers
    ///     a choice between the current and next Compliance Year (see <see cref="BasePrnViewModel.HasChoiceOfAcceptanceYear"/>).
    /// </summary>
    public bool HasDecemberWasteMultiYearPrnAwaitingAcceptance { get; set; }

    public ObligationStatus OverallStatus { get; set; }
    public ComplianceDeclarationStatus? ComplianceDeclarationStatus { get; set; }
    public string? ComplianceDeclarationId { get; set; }

    public List<PrnMaterialObligationViewModel> MaterialObligationViewModels { get; set; }

    public List<PrnMaterialObligationViewModel> GlassMaterialObligationViewModels { get; set; }
    
    public CsocViewModel? CsocViewModel { get; set; }
}