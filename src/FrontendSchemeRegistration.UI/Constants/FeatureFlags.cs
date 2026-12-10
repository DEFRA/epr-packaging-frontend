namespace FrontendSchemeRegistration.UI.Constants;

using System.Diagnostics.CodeAnalysis;

[ExcludeFromCodeCoverage]
public static class FeatureFlags
{
    public const string ShowLanguageSwitcher = "ShowLanguageSwitcher";
    public const string ShowComplianceSchemeMemberManagement = "ShowComplianceSchemeMemberManagement";
    public const string ShowRegistrationResubmission = "ShowRegistrationResubmission";
    public const string ShowSubsidiariesSingleUploadJourney = "ShowSubsidiariesSingleUploadJourney";
    public const string ShowSubsidiaries = "ShowSubsidiaries";
    public const string ShowSubsidiariesRemoveLink = "ShowSubsidiariesRemoveLink";
    public const string ShowSubsidiaryJoinerAndLeaverColumns = "ShowSubsidiaryJoinerAndLeaverColumns";
    public const string EnableSubsidiaryJoinerAndLeaverColumns = "EnableSubsidiaryJoinerAndLeaverColumns";
    public const string ShowPrn = "ShowPrn";
    public const string OverridePrnCurrentDateForTestingPurposes = "OverridePrnCurrentDateForTestingPurposes";
    public const string EnableCsvDownload = "EnableCsvDownload";
    public const string EnableTransitionalPackagingUnitsColumn = "EnableTransitionalPackagingUnitsColumn";
    public const string EnableRecyclabilityRatingColumn = "EnableRecyclabilityRatingColumn";
    public const string ShowAllSubsidiaries = "ShowAllSubsidiaries";
    public const string ImplementPackagingDataResubmissionJourney = "ImplementPackagingDataResubmissionJourney";
    public const string ShowSessionTimeoutWarning = "ShowSessionTimeoutWarning";
    public const string ShowYourFeedbackFooter = "ShowYourFeedbackFooter";
    public const string ShowWasteTile = "ShowWasteTile";
    public const string ShowDecemberWaste = "ShowDecemberWaste";
    public const string ShowMultiYearObligations = "ShowMultiYearObligations";
    public const string ShowServiceNowFooterLink = "ShowServiceNowFooterLink";
    public const string UseGraphApiForExtendedUserClaims = "UseGraphApiForExtendedUserClaims";

    public const string ShowNotificationBanner = "ShowNotificationBanner";
    public const string CsocEnabled = nameof(CsocEnabled);
    public const string ShowPrnsOnCdp = nameof(ShowPrnsOnCdp);
    public const string RedirectPrnPagesToCdp = nameof(RedirectPrnPagesToCdp);
    public const string EnableRegistrationFeeParametersViaPaymentService = nameof(EnableRegistrationFeeParametersViaPaymentService);
    public const string EnableRegistrationFeeCalculationViaPaymentService = nameof(EnableRegistrationFeeCalculationViaPaymentService);
}