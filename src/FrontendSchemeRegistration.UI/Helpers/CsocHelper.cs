namespace FrontendSchemeRegistration.UI.Helpers;

using System.Globalization;
using Application.Extensions;
using Application.Options;
using Constants;
using EPR.Common.Authorization.Models;
using Extensions;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.FeatureManagement;
using Sessions;

public static class CsocHelper
{
    private const string ProducerPathPrefix = "/producer";
    private const string CsoPathPrefix = "/cso";

    /// <summary>
    ///     The account home tile's link to EPR Next Gen Manage Obligations (its 'Choose a year' page), or null when
    ///     there is no EPR Next Gen address to link to.
    /// </summary>
    public static string? GetManageObligationsHref(
        CsocOptions options,
        Organisation organisation,
        RegistrationSession? registrationSession) =>
        GetChooseObligationYearUrl(options.WasteObligationsBaseAddress, organisation, registrationSession);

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
        string? id)
    {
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

        if (yearQuery.HasValue)
        {
            pagePath = QueryHelpers.AddQueryString(pagePath, "year", yearQuery.Value.ToString(CultureInfo.InvariantCulture));
        }

        return GetWasteObligationsOrganisationUrl(baseEndpoint, organisation, registrationSession, pagePath);
    }

    private static Guid GetSchemeId(Guid organisationId, RegistrationSession? registrationSession) =>
        registrationSession?.SelectedComplianceScheme?.Id ?? organisationId;

    private static string? AppendLangQuery(string? url)
    {
        if (string.IsNullOrEmpty(url))
        {
            return url;
        }

        // Waste Obligations keeps the language in the session, so every link to it says which language to use,
        // English included. Without it, an English visit could keep showing a Welsh session.
        var locale = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        var language = string.Equals(locale, Language.Welsh, StringComparison.OrdinalIgnoreCase)
            ? Language.Welsh
            : Language.English;

        return QueryHelpers.AddQueryString(url, "lang", language);
    }

    public static string? GetWasteObligationsClearSessionUrl(string? wasteObligationsBaseAddress)
    {
        var baseAddress = wasteObligationsBaseAddress?.TrimEnd('/');
        return string.IsNullOrEmpty(baseAddress) ? null : $"{baseAddress}/clear-session";
    }

    public static string ResolveSignOutCallbackUrl(
        string signedOutCallbackUrl,
        string? wasteObligationsBaseAddress)
    {
        return GetWasteObligationsClearSessionUrl(wasteObligationsBaseAddress) ?? signedOutCallbackUrl;
    }
}
