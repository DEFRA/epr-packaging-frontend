namespace FrontendSchemeRegistration.UI.ViewModels;

using System.Diagnostics.CodeAnalysis;
using Application.DTOs.ComplianceScheme;
using FrontendSchemeRegistration.Application.DTOs.Submission;

[ExcludeFromCodeCoverage]
public class ComplianceSchemeLandingViewModel
{
    public Guid CurrentComplianceSchemeId { get; set; }

    public string OrganisationName { get; set; }

    public List<ComplianceSchemeDto> ComplianceSchemes { get; set; }

    public ComplianceSchemeSummary CurrentTabSummary { get; set; }

    public NotificationViewModel Notification { get; set; } = new();

    public List<DatePeriod> SubmissionPeriods { get; set; } = new();
      
    /// <summary>
    /// Obligation year
    /// </summary>
    public string ComplianceYear { get; set; }

    /// <summary>
    /// Statement of compliance submission deadline for the current obligation year.
    /// </summary>
    public DateTime ObligationDeadline { get; set; }

    public int ComplianceYearAsInteger(string complianceYear)
    {
        var yearInt = int.TryParse(complianceYear, out var year) ? year : 0;
        return yearInt;
    }
    
    public bool IsApprovedUser { get; set; }

    public ResubmissionTaskListViewModel ResubmissionTaskListViewModel { get; set; }

    public SubmissionPeriod PackagingResubmissionPeriod { get; set; }
    public CsocViewModel? CsocViewModel { get; set; }

    /// <summary>
    ///     The 'Manage recycling obligations' tile's link to EPR Next Gen; null (no EPR Next Gen address) keeps the
    ///     packaging link.
    /// </summary>
    public string? ManageObligationsHref { get; set; }

    public RegisterYourMembersViewModel GetRegisterYourMembersViewModel() => new() {ComplianceSchemeSummary = CurrentTabSummary};
}