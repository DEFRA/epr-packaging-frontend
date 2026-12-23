namespace FrontendSchemeRegistration.UI.Component.UnitTests.Tests;

using System.Net;
using System.Text.Json;
using Application.DTOs.ComplianceScheme;
using Application.Constants;
using Application.Enums;
using EPR.Common.Authorization.Models;
using Extensions;
using FluentAssertions;
using Infrastructure;
using MockServer.WebApi;
using Sessions;
using UI.Constants;
using UI.Sessions;

public class CdpRedirectTests
{
    private const string NoteId = "00000000-0000-0000-0000-000000000001";

    private ComponentTestContext Context { get; } = new();

    [TestCase("manage-your-recycling-obligations?year=2027", "/obligations?year=2027")]
    [TestCase("manage-your-recycling-obligations/plastic?year=2027", "/obligations/plastic?year=2027")]
    [TestCase("choose-your-recycling-obligations-year", "/obligations/choose-year")]
    [TestCase("certificate-of-compliance-record", "/obligations/compliance-record?year=2025")]
    [TestCase("selected-prn/" + NoteId, "/prns/" + NoteId)]
    [TestCase("accept-prn/" + NoteId, "/prns/" + NoteId)]
    [TestCase("reject-prn/" + NoteId, "/prns/" + NoteId)]
    [TestCase("confirm-accept-bulk", "/prns")]
    [TestCase("view-awaiting-acceptance-alt", "/prns")]
    [TestCase("download-prns-csv?year=2027", "/obligations/prns.csv?year=2027")]
    [TestCase("download-prns-csv", "/obligations/choose-year")]
    public async Task OnAFirstVisitFromABookmark_RedirectsToTheMatchingCdpPage(string azurePage, string cdpPage)
    {
        SetUp();
        await Context.Client.AuthenticateDefaultUser();

        var response = await Context.Client.GetAsync($"/report-data/{azurePage}");

        response.StatusCode.Should().Be(HttpStatusCode.Found);
        response.Headers.Location!.ToString().Should()
            .MatchRegex("^https://understanding-obligations/producer/[0-9a-f-]{36}/")
            .And.EndWith(cdpPage + (cdpPage.Contains('?') ? "&lang=en" : "?lang=en"));
    }

    [Test]
    public async Task AfterASingleAccept_ForwardsToTheCdpNoteWithoutARedirect()
    {
        SetUp();
        await Context.Client.AuthenticateDefaultUser();

        var response = await Context.Client.GetAsync($"/report-data/{PagePaths.Prns.Accepted}/{NoteId}?afterSubmit=True");

        response.StatusCode.Should().Be(HttpStatusCode.OK, "Location was {0}", response.Headers.Location);
        (await response.Content.ReadAsStringAsync()).Should()
            .Contain("<meta http-equiv=\"refresh\" content=\"0;url=https://understanding-obligations/producer/")
            .And.Contain($"/prns/{NoteId}");
    }

    [Test]
    public async Task AfterSelectingNotesOnAnOpenList_ForwardsToTheCdpListWithoutARedirect()
    {
        SetUp();
        await Context.Client.AuthenticateDefaultUser();

        var response = await Context.Client.GetAsync($"/report-data/{PagePaths.Prns.AskToAcceptMany}?afterSubmit=True");

        response.StatusCode.Should().Be(HttpStatusCode.OK, "Location was {0}", response.Headers.Location);
        (await response.Content.ReadAsStringAsync()).Should()
            .Contain("<meta http-equiv=\"refresh\" content=\"0;url=https://understanding-obligations/producer/")
            .And.Contain("/prns?lang=en\">");
    }

    [Test]
    public async Task ThePrnSearch_StaysOnAzure()
    {
        SetUp();
        await Context.Client.AuthenticateDefaultUser();

        var response = await Context.Client.GetAsync($"/report-data/{PagePaths.Prns.Search}");

        response.StatusCode.Should().Be(HttpStatusCode.OK, "Location was {0}", response.Headers.Location);
    }

    [Test]
    public async Task InWelsh_RedirectsToTheCdpPageInWelsh()
    {
        SetUp();
        await Context.Client.AuthenticateDefaultUser();

        var response = await Context.Client.GetAsync($"/report-data/{PagePaths.Prns.ObligationsHome}?year=2027&lang=cy");

        response.StatusCode.Should().Be(HttpStatusCode.Found);
        response.Headers.Location!.ToString().Should().EndWith("/obligations?year=2027&lang=cy");
    }

    [Test]
    public async Task ForAComplianceSchemeWithASchemeChosen_RedirectsToThatSchemesPage()
    {
        SetUp(OrganisationRoles.ComplianceScheme);
        await Context.Client.AuthenticateDefaultUser();
        Context.GetSessionStore().Session.Set(
            nameof(FrontendSchemeRegistrationSession),
            JsonSerializer.SerializeToUtf8Bytes(new FrontendSchemeRegistrationSession
            {
                RegistrationSession = new RegistrationSession
                {
                    SelectedComplianceScheme = new ComplianceSchemeDto { Id = Accounts.ComplianceSchemeId }
                }
            }));

        var response = await Context.Client.GetAsync($"/report-data/{PagePaths.Prns.ObligationsHome}?year=2027");

        response.StatusCode.Should().Be(HttpStatusCode.Found);
        response.Headers.Location!.ToString().Should()
            .Be($"https://understanding-obligations/cso/{Accounts.ComplianceSchemeId}/obligations?year=2027&lang=en");
    }

    [Test]
    public async Task ForAComplianceSchemeWithNoSchemeChosen_RedirectsToTheirOnlySchemesPage()
    {
        SetUp(OrganisationRoles.ComplianceScheme);
        await Context.Client.AuthenticateDefaultUser();

        var response = await Context.Client.GetAsync($"/report-data/{PagePaths.Prns.ObligationsHome}?year=2027");

        response.StatusCode.Should().Be(HttpStatusCode.Found);
        response.Headers.Location!.ToString().Should()
            .Be($"https://understanding-obligations/cso/{Accounts.ComplianceSchemeId}/obligations?year=2027&lang=en");
    }

    [Test]
    public async Task ForAComplianceSchemeWithSeveralSchemesAndNoneChosen_RedirectsToAccountHome()
    {
        SetUp(OrganisationRoles.ComplianceScheme, severalSchemes: true);
        await Context.Client.AuthenticateDefaultUser();

        var response = await Context.Client.GetAsync($"/report-data/{PagePaths.Prns.ObligationsHome}?year=2027");

        response.StatusCode.Should().Be(HttpStatusCode.Found);
        response.Headers.Location!.ToString().Should().EndWith(PagePaths.ComplianceSchemeLanding);
    }

    [Test]
    public async Task WithTheRedirectSwitchedOff_ShowsTheAzurePage()
    {
        SetUp(redirect: false);
        await Context.Client.AuthenticateDefaultUser();
        Context.GetSessionStore().Session.Set(
            nameof(FrontendSchemeRegistrationSession),
            JsonSerializer.SerializeToUtf8Bytes(new FrontendSchemeRegistrationSession
            {
                UserData = new UserData
                {
                    ServiceRole = ServiceRoleConstants.Approved,
                    Organisations = [new Organisation { Id = Guid.NewGuid(), OrganisationRole = OrganisationRoles.Producer }]
                }
            }));

        var response = await Context.Client.GetAsync($"/report-data/{PagePaths.Prns.ChooseYear}");

        response.StatusCode.Should().Be(HttpStatusCode.OK, "Location was {0}", response.Headers.Location);
        (await response.Content.ReadAsStringAsync()).Should().Contain("name=\"SelectedYear\"");
    }

    [TearDown]
    public void TearDown()
    {
        Context.Dispose();
    }

    private void SetUp(
        string organisationRole = OrganisationRoles.Producer,
        bool redirect = true,
        bool severalSchemes = false)
    {
        Context.SetUp(
            overrideSession: true,
            additionalConfig: new Dictionary<string, string?>
            {
                { "FeatureManagement:ShowPrn", "true" },
                { "FeatureManagement:ShowMultiYearObligations", "true" },
                { "FeatureManagement:ShowPrnsOnCdp", redirect ? "true" : "false" }
            },
            new WebApiOptions
            {
                ServiceRole = ServiceRoleConstants.Approved,
                OrganisationRole = organisationRole,
                HasSecondComplianceScheme = severalSchemes
            });
    }
}
