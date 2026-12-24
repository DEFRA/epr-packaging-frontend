using System.Diagnostics.CodeAnalysis;
using FrontendSchemeRegistration.Application.DTOs.Submission;

namespace FrontendSchemeRegistration.UI.ViewModels;

using Application.DTOs.ComplianceScheme;
using Shared;

[ExcludeFromCodeCoverage]
public class HomePageSelfManagedViewModel
{
    public string OrganisationName { get; set; } = string.Empty;

    public string OrganisationNumber { get; set; } = string.Empty;

    public bool CanSelectComplianceScheme { get; set; }

    public string OrganisationRole { get; set; } = string.Empty;

    /// <summary>
    /// Obligation year
    /// </summary>
    public string ComplianceYear { get; set; }

    /// <summary>
    /// Certificate of compliance submission deadline for the current obligation year.
    /// </summary>
    public DateTime ObligationDeadline { get; set; }

    public string LastYear => (DateTime.Now.Year - 1).ToString();

    public NotificationViewModel Notification { get; set; } = new NotificationViewModel();

    public ResubmissionTaskListViewModel ResubmissionTaskListViewModel { get; set; }
    public IEnumerable<RegistrationApplicationViewModel> RegistrationApplications { get; set; } = []; 

    public SubmissionPeriod PackagingResubmissionPeriod { get; set; }
    
    public CsocViewModel? CsocViewModel { get; set; }

    /// <summary>
    ///     The 'Manage recycling obligations' tile's link to EPR Next Gen; null (no EPR Next Gen address) keeps the
    ///     packaging link.
    /// </summary>
    public string? ManageObligationsHref { get; set; }
}

[ExcludeFromCodeCoverage]
public class RegisterYourMembersViewModel
{
    public string RegisterYourMembersLink = "MembersRegistrationSubmissionPeriodSelection";
    public ComplianceSchemeSummary ComplianceSchemeSummary { get; set; }//carried over for nation data
}
