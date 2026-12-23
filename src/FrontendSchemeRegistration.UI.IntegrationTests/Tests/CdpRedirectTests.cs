namespace FrontendSchemeRegistration.UI.IntegrationTests.Tests;

using System.Net;
using FluentAssertions;
using FrontendSchemeRegistration.MockServer.WebApi;
using FrontendSchemeRegistration.UI.Constants;

[TestFixture(OrganisationRoles.Producer)]
[TestFixture(OrganisationRoles.ComplianceScheme)]
public class CdpRedirectTests(string organisationRole) : TestBase
{
    private const string CdpBaseAddress = "https://obligations.test";
    private const string NoteId = "00000000-0000-0000-0000-000000000001";

    [SetUp]
    public async Task SignInWithoutFollowingRedirects()
    {
        await ReconfigureAsync(
            new Dictionary<string, string?>
            {
                ["FeatureManagement:ShowPrnsOnCdp"] = "true",
                ["FeatureManagement:ShowMultiYearObligations"] = "true",
                ["Csoc:WasteObligationsBaseAddress"] = CdpBaseAddress
            },
            new WebApiOptions { OrganisationRole = organisationRole },
            followRedirects: false);
    }

    [TestCase("manage-your-recycling-obligations?year=2027", "/obligations?year=2027")]
    [TestCase("manage-your-recycling-obligations/plastic?year=2027", "/obligations/plastic?year=2027")]
    [TestCase("manage-your-recycling-obligations/Plastic?year=2027", "/obligations/plastic?year=2027")]
    [TestCase("manage-your-recycling-obligations/RemainingGlass?year=2027", "/obligations/glass?year=2027")]
    [TestCase("choose-your-recycling-obligations-year", "/obligations/choose-year")]
    [TestCase("certificate-of-compliance-record", "/obligations/compliance-record?year=2025")]
    [TestCase("download-prns-csv", "/obligations/choose-year")]
    [TestCase("download-prns-csv?year=2027", "/obligations/prns.csv?year=2027")]
    [TestCase("confirm-accept-prn", "/prns")]
    [TestCase("confirm-reject-prn", "/prns")]
    [TestCase("accept-bulk-passthrough", "/prns")]
    [TestCase("view-awaiting-acceptance-alt", "/prns")]
    [TestCase("accept-bulk", "/prns")]
    [TestCase("accept-bulk?year=2025", "/obligations/compliance-record?year=2025")]
    [TestCase("selected-prn/" + NoteId + "?year=2022", "/obligations/compliance-record?year=2025")]
    [TestCase("confirm-accept-bulk", "/prns")]
    [TestCase("accepted-prns", "/prns")]
    [TestCase("selected-prn/" + NoteId, "/prns/" + NoteId)]
    [TestCase("accept-prn/" + NoteId, "/prns/" + NoteId)]
    [TestCase("reject-prn/" + NoteId, "/prns/" + NoteId)]
    [TestCase("choose-acceptance-year/" + NoteId, "/prns/" + NoteId)]
    [TestCase("accepted-prn/" + NoteId, "/prns/" + NoteId)]
    [TestCase("rejected-prn/" + NoteId, "/prns/" + NoteId)]
    [TestCase("download-selected-prn-pdf/" + NoteId, "/prns/" + NoteId)]
    [TestCase("download-accepted-prn-pdf/" + NoteId, "/prns/" + NoteId)]
    [TestCase("download-rejected-prn-pdf/" + NoteId, "/prns/" + NoteId)]
    [Category("IntegrationTest")]
    public async Task PackagingPage_RedirectsToTheMatchingCdpPageForTheOrganisation(string packagingPage, string cdpPage)
    {
        var response = await Client.GetAsync($"/report-data/{packagingPage}");

        response.Should().HaveStatusCode(HttpStatusCode.Found);
        var location = response.Headers.Location!.ToString();

        // Every link to Waste Obligations says the language, English included.
        var expectedCdpPage = cdpPage + (cdpPage.Contains('?') ? "&lang=en" : "?lang=en");
        if (organisationRole == OrganisationRoles.ComplianceScheme)
        {
            location.Should().Be($"{CdpBaseAddress}/cso/{Accounts.ComplianceSchemeId}{expectedCdpPage}");
        }
        else
        {
            location.Should().MatchRegex($"^{CdpBaseAddress}/producer/[0-9a-f-]{{36}}/").And.EndWith(expectedCdpPage);
        }
    }
}
