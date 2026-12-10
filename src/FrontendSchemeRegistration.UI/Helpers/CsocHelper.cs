namespace FrontendSchemeRegistration.UI.Helpers;

using System.Globalization;
using Application.Enums;
using Application.Extensions;
using Application.Options;
using Application.Services.Interfaces;
using Constants;
using EPR.Common.Authorization.Models;
using Extensions;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Logging;
using Microsoft.FeatureManagement;
using Sessions;
using ViewModels;
using ViewModels.Prns;

public static class CsocHelper
{
    private const string ProducerPathPrefix = "/producer";
    private const string CsoPathPrefix = "/cso";

    public static async Task<CsocViewModel?> CreateViewModel(IFeatureManager featureManager,
        bool isApprovedUser,
        Organisation organisation,
        DateTime now,
        CsocOptions options,
        PrnObligationViewModel? prnObligationViewModel = null,
        RegistrationSession? registrationSession = null)
    {
        var enabled = await featureManager.IsEnabledAsync(FeatureFlags.CsocEnabled);
        if (!enabled) return null;

        // The obligations page passes the year being viewed (e.g. chosen on the Choose a year page), whose deadline is
        // the end of the following January. Otherwise, use the current compliance year.
        var hasYear = prnObligationViewModel is { ComplianceYear: > 0 };
        var year = hasYear ? prnObligationViewModel!.ComplianceYear : now.GetComplianceYear();
        var submissionDeadline = hasYear
            ? new DateTime(year + 1, 1, 31, 0, 0, 0, DateTimeKind.Unspecified)
            : now.GetCsocSubmissionDeadline();
        var complianceDeclarationStatus = prnObligationViewModel?.ComplianceDeclarationStatus;

        return new CsocViewModel
        {
            IsApprovedUser = isApprovedUser,
            IsDirectProducer = organisation.IsDirectProducer(),
            IsComplianceScheme = organisation.IsComplianceScheme(),
            SubmissionDeadline = submissionDeadline,
            ComplianceYear = year,
            IsSubmissionDeadlinePassed = now.IsAfterUkDate(submissionDeadline),
            WasteObligationsBaseAddress = AppendLangQuery(
                GetWasteObligationsBaseAddress(
                    options.WasteObligationsBaseAddress,
                    organisation,
                    year,
                    complianceDeclarationStatus,
                    prnObligationViewModel?.ComplianceDeclarationId,
                    registrationSession)),
            IsObligationDataSubmitted = prnObligationViewModel is not null &&
                                        prnObligationViewModel.OverallStatus != ObligationStatus.NoDataYet,
            ComplianceDeclarationStatus = complianceDeclarationStatus,
            NationId = prnObligationViewModel?.NationId
        };
    }

    public static async Task<PrnObligationViewModel?> TryGetCsocObligationViewModelAsync(
        IFeatureManager featureManager,
        IWebApiGatewayClient webApiGatewayClient,
        ILogger logger,
        int complianceYear)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.CsocEnabled))
        {
            return null;
        }

        try
        {
            var declaration = await webApiGatewayClient.GetLatestComplianceDeclaration(complianceYear);
            if (declaration is null)
            {
                return new PrnObligationViewModel();
            }

            return new PrnObligationViewModel
            {
                ComplianceDeclarationStatus = declaration.Status,
                ComplianceDeclarationId = declaration.Id
            };
        }
        catch (HttpRequestException ex)
        {
            return HandleLoadFailure(ex);
        }
        catch (System.Text.Json.JsonException ex)
        {
            return HandleLoadFailure(ex);
        }

        PrnObligationViewModel HandleLoadFailure(Exception ex)
        {
            logger.LogWarning(ex, "Failed to load compliance declaration for year {ComplianceYear}", complianceYear);
            return new PrnObligationViewModel();
        }
    }

    public static string? GetAcceptRejectPrnsUrl(
        string? baseEndpoint,
        Organisation organisation,
        int year,
        RegistrationSession? registrationSession) =>
        GetWasteObligationsOrganisationUrl(baseEndpoint, organisation, registrationSession, $"/prns?year={year}");

    /// <summary>
    ///     The account home tile's link to EPR Next Gen Manage Obligations (its 'Choose a year' page) when
    ///     ShowPrnsOnCdp is on, or null to keep the packaging link.
    /// </summary>
    public static async Task<string?> GetManageObligationsHrefAsync(
        IFeatureManager featureManager,
        CsocOptions options,
        Organisation organisation,
        RegistrationSession? registrationSession)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.ShowPrnsOnCdp))
        {
            return null;
        }

        return GetChooseObligationYearUrl(options.WasteObligationsBaseAddress, organisation, registrationSession);
    }

    /// <summary>
    ///     The EPR Next Gen 'Choose a year' page for the organisation (producer) or selected compliance scheme, which
    ///     leads on to that year's Manage Obligations page.
    /// </summary>
    public static string? GetChooseObligationYearUrl(
        string? baseEndpoint,
        Organisation organisation,
        RegistrationSession? registrationSession) =>
        GetWasteObligationsOrganisationUrl(baseEndpoint, organisation, registrationSession, "/obligations/choose-year");

    /// <summary>
    ///     The EPR Next Gen PRN page for one PRN or PERN (by its external id), for the year the user is in. From the
    ///     search, it says so, and the page's Back link returns to the search.
    /// </summary>
    public static string? GetPrnUrl(
        string? baseEndpoint,
        Organisation organisation,
        RegistrationSession? registrationSession,
        Guid prnId,
        int year,
        bool fromSearch = false) =>
        GetWasteObligationsOrganisationUrl(
            baseEndpoint,
            organisation,
            registrationSession,
            $"/prns/{prnId}?year={year}" + (fromSearch ? "&from=search" : string.Empty));

    private static string? GetWasteObligationsOrganisationUrl(
        string? baseEndpoint,
        Organisation organisation,
        RegistrationSession? registrationSession,
        string pathSuffix)
    {
        if (string.IsNullOrWhiteSpace(baseEndpoint) || !organisation.Id.HasValue)
        {
            return null;
        }

        var normalizedBaseEndpoint = baseEndpoint.TrimEnd('/');
        var organisationId = organisation.Id.Value;

        string path;
        if (organisation.IsComplianceScheme())
        {
            path = $"{CsoPathPrefix}/{GetSchemeId(organisationId, registrationSession)}{pathSuffix}";
        }
        else if (organisation.IsDirectProducer())
        {
            path = $"{ProducerPathPrefix}/{organisationId}{pathSuffix}";
        }
        else
        {
            return null;
        }

        return AppendLangQuery($"{normalizedBaseEndpoint}{path}");
    }

    public static string? GetCdpPageUrl(
        string? baseEndpoint,
        Organisation organisation,
        RegistrationSession? registrationSession,
        CdpPage page,
        int? year,
        string? material,
        string? id,
        IReadOnlyDictionary<string, string?>? listQuery = null)
    {
        if (string.IsNullOrWhiteSpace(baseEndpoint) || !organisation.Id.HasValue)
        {
            return null;
        }

        string organisationPath;
        if (organisation.IsComplianceScheme())
        {
            organisationPath = $"{CsoPathPrefix}/{GetSchemeId(organisation.Id.Value, registrationSession)}";
        }
        else if (organisation.IsDirectProducer())
        {
            organisationPath = $"{ProducerPathPrefix}/{organisation.Id.Value}";
        }
        else
        {
            return null;
        }

        var (pagePath, yearQuery) = page switch
        {
            CdpPage.Obligations => ("/obligations", year),
            CdpPage.ObligationsPerMaterial => ($"/obligations/{Uri.EscapeDataString(material ?? string.Empty)}", year),
            CdpPage.ChooseYear => ("/obligations/choose-year", null),
            CdpPage.ComplianceRecord => ("/obligations/compliance-record", ObligationYearOptions.CsocUnavailablePastYear),
            CdpPage.PrnList => ("/prns", year),
            CdpPage.Prn => ($"/prns/{Uri.EscapeDataString(id ?? string.Empty)}", year),
            CdpPage.PrnsCsv => ("/obligations/prns.csv", year),
            _ => throw new ArgumentOutOfRangeException(nameof(page), page, null)
        };

        var url = $"{baseEndpoint.TrimEnd('/')}{organisationPath}{pagePath}";
        if (yearQuery.HasValue)
        {
            url = QueryHelpers.AddQueryString(url, "year", yearQuery.Value.ToString(CultureInfo.InvariantCulture));
        }

        if (listQuery is not null)
        {
            url = QueryHelpers.AddQueryString(url, listQuery);
        }

        return AppendLangQuery(url);
    }

    private static string? GetWasteObligationsBaseAddress(
        string? baseEndpoint,
        Organisation organisation,
        int complianceYear,
        ComplianceDeclarationStatus? complianceDeclarationStatus,
        string? complianceDeclarationId,
        RegistrationSession? registrationSession)
    {
        if (string.IsNullOrWhiteSpace(baseEndpoint) ||
            !organisation.Id.HasValue)
        {
            return baseEndpoint;
        }

        var documentType = GetDocumentType(organisation);

        if (documentType is null)
        {
            return baseEndpoint;
        }

        var normalizedBaseEndpoint = baseEndpoint.TrimEnd('/');
        var organisationId = organisation.Id.Value;
        var canView = complianceDeclarationStatus is ComplianceDeclarationStatus.Submitted
            or ComplianceDeclarationStatus.Accepted;

        return documentType switch
        {
            "certificate" when canView && !string.IsNullOrWhiteSpace(complianceDeclarationId) =>
                $"{normalizedBaseEndpoint}{ProducerPathPrefix}/{organisationId}/compliance/certificate/{complianceDeclarationId}",
            "certificate" =>
                $"{normalizedBaseEndpoint}{ProducerPathPrefix}/{organisationId}/compliance/certificate?year={complianceYear}",
            "statement" when canView && !string.IsNullOrWhiteSpace(complianceDeclarationId) =>
                $"{normalizedBaseEndpoint}{CsoPathPrefix}/{GetSchemeId(organisationId, registrationSession)}/compliance/statement/{complianceDeclarationId}",
            "statement" =>
                $"{normalizedBaseEndpoint}{CsoPathPrefix}/{GetSchemeId(organisationId, registrationSession)}/compliance/statement?year={complianceYear}",
            _ => baseEndpoint
        };
    }

    private static string? GetDocumentType(Organisation organisation)
    {
        if (organisation.IsComplianceScheme())
        {
            return "statement";
        }

        if (organisation.IsDirectProducer())
        {
            return "certificate";
        }

        return null;
    }

    private static Guid GetSchemeId(Guid organisationId, RegistrationSession? registrationSession) =>
        registrationSession?.SelectedComplianceScheme?.Id ?? organisationId;

    private static string? AppendLangQuery(string? url)
    {
        if (string.IsNullOrEmpty(url))
        {
            return url;
        }

        var locale = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;

        if (!string.Equals(locale, Language.Welsh, StringComparison.OrdinalIgnoreCase))
        {
            return url;
        }

        return QueryHelpers.AddQueryString(url, "lang", Language.Welsh);
    }

    public static string? GetWasteObligationsClearSessionUrl(string? wasteObligationsBaseAddress)
    {
        var baseAddress = wasteObligationsBaseAddress?.TrimEnd('/');
        return string.IsNullOrEmpty(baseAddress) ? null : $"{baseAddress}/clear-session";
    }

    public static string ResolveSignOutCallbackUrl(
        string signedOutCallbackUrl,
        bool csocEnabled,
        string? wasteObligationsBaseAddress)
    {
        if (!csocEnabled)
        {
            return signedOutCallbackUrl;
        }

        return GetWasteObligationsClearSessionUrl(wasteObligationsBaseAddress) ?? signedOutCallbackUrl;
    }
}
