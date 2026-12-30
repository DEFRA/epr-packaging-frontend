namespace FrontendSchemeRegistration.UI.Component.UnitTests.Tests;

using System.Net;
using System.Text.Json;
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

/// <summary>
///     Forms sent from an Azure page that was already open when the redirect to CDP was switched on. Its content security
///     policy blocks a form post that is redirected to CDP, so what follows the post must be a page, not a redirect.
/// </summary>
public class AlreadyOpenPageTests
{
    private const string NoteId = "00000000-0000-0000-0000-000000000001";
    private const string AcceptedNoteId = "00000000-0000-0000-0000-000000000005";
    private const string ForwardToCdp = "<meta http-equiv=\"refresh\" content=\"0;url=https://understanding-obligations/producer/";

    private ComponentTestContext Context { get; } = new();

    [TearDown]
    public void TearDown() => Context.Dispose();

    [TestCase(PagePaths.Prns.ConfirmAccept)]
    [TestCase(PagePaths.Prns.ConfirmReject)]
    public async Task AcceptingOrRejectingANote_ForwardsToItsCdpPage(string form)
    {
        await SetUp();

        var page = await SubmitAndFollow(form, new() { { "ExternalId", NoteId } });

        page.Should().Contain(ForwardToCdp).And.Contain($"/prns/{NoteId}?lang=en\">");
    }

    [TestCase("2025", "/obligations/compliance-record?year=2025&amp;lang=en\">")]
    [TestCase("2026", "/obligations?year=2026&amp;lang=en\">")]
    public async Task ChoosingAYear_ForwardsToTheCdpPageForThatYear(string year, string cdpPage)
    {
        await SetUp();

        var page = await SubmitAndFollow(PagePaths.Prns.ChooseYear, new() { { "SelectedYear", year } });

        page.Should().Contain(ForwardToCdp).And.Contain(cdpPage);
    }

    [Test]
    public async Task SelectingNotesOnTheAwaitingAcceptanceList_ForwardsToTheCdpList()
    {
        await SetUp();

        var page = await SubmitAndFollow(
            PagePaths.Prns.BeforeAskToAcceptMany,
            new() { { "Prns[0].ExternalId", NoteId }, { "Prns[0].IsSelected", "true" } });

        page.Should().Contain(ForwardToCdp).And.Contain("/prns?lang=en\">");
    }

    [Test]
    public async Task ChoosingAnAcceptanceYear_ForwardsToTheNotesCdpPage()
    {
        await SetUp();

        var page = await SubmitAndFollow($"{PagePaths.Prns.AskToChooseAcceptanceYear}/{NoteId}", new() { { "SelectedYear", "2026" } });

        page.Should().Contain(ForwardToCdp).And.Contain($"/prns/{NoteId}?lang=en\">");
    }

    [TestCase(PagePaths.Prns.BeforeAskToAcceptMany, NoteId, Description = "no note selected")]
    [TestCase(PagePaths.Prns.ConfirmAcceptMany, AcceptedNoteId, Description = "no note can still be accepted")]
    public async Task ABulkAcceptWithNothingToAccept_ForwardsToTheCdpList(string form, string noteId)
    {
        await SetUp();

        var page = await SubmitAndFollow(form, new() { { "Prns[0].ExternalId", noteId }, { "Prns[0].IsSelected", "false" } });

        page.Should().Contain(ForwardToCdp).And.Contain("/prns?lang=en\">");
    }

    [TestCase(PagePaths.UpdateCookieAcceptance)]
    [TestCase(PagePaths.AcknowledgeCookieAcceptance)]
    public async Task UsingTheCookieBanner_ForwardsToTheCdpPage(string form)
    {
        await SetUp();
        var openPage = Uri.EscapeDataString($"/report-data/{PagePaths.Prns.AskToAccept}/{NoteId}");

        var page = await SubmitAndFollow($"{form.TrimStart('/')}?returnUrl={openPage}", new() { { "cookies", "accept" } });

        page.Should().Contain(ForwardToCdp).And.Contain($"/prns/{NoteId}?lang=en\">");
    }

    [Test]
    public async Task AcceptingNotesInBulk_ShowsTheAzureConfirmation()
    {
        await SetUp();

        var next = await Submit(PagePaths.Prns.ConfirmAcceptMany, new() { { "Prns[0].ExternalId", NoteId } });
        // The mock API never changes a note's status, so confirm one it already holds as accepted.
        SetSession(new PrnSession { SelectedPrnIds = [Guid.Parse(AcceptedNoteId)] });
        var page = await Follow(next);

        page.Should().Contain("govuk-panel").And.NotContain("http-equiv=\"refresh\"");
    }

    private async Task<string> SubmitAndFollow(string path, Dictionary<string, string> form) =>
        await Follow(await Submit(path, form));

    private async Task<string> Submit(string path, Dictionary<string, string> form)
    {
        form.Add("__RequestVerificationToken", "not-validated-in-component-tests");

        var submitted = await Context.Client.PostAsync($"/report-data/{path}", form);
        submitted.StatusCode.Should().Be(HttpStatusCode.Redirect);
        var next = submitted.Headers.Location!.ToString();
        next.Should().StartWith("/report-data/", "the redirect that follows a form must stay on this site");
        return next;
    }

    private async Task<string> Follow(string path)
    {
        var response = await Context.Client.GetAsync(path);
        response.StatusCode.Should().Be(HttpStatusCode.OK, "Location was {0}", response.Headers.Location);
        return await response.Content.ReadAsStringAsync();
    }

    private async Task SetUp()
    {
        Context.SetUp(
            overrideSession: true,
            additionalConfig: new Dictionary<string, string?>
            {
                { "FeatureManagement:ShowPrn", "true" },
                { "Csoc:WasteObligationsBaseAddress", ConfigBuilder.WasteObligationsBaseAddress },
                { "FeatureManagement:ShowMultiYearObligations", "true" }
            },
            new WebApiOptions
            {
                ServiceRole = ServiceRoleConstants.Approved,
                OrganisationRole = OrganisationRoles.Producer,
                PrnOrganisationData = WebApiOptions.PrnOrganisationDataType.DecemberWasteAwaitingAcceptance
            });

        await Context.Client.AuthenticateDefaultUser();
        SetSession(new PrnSession());
    }

    private void SetSession(PrnSession prnSession) =>
        Context.GetSessionStore().Session.Set(
            nameof(FrontendSchemeRegistrationSession),
            JsonSerializer.SerializeToUtf8Bytes(new FrontendSchemeRegistrationSession
            {
                UserData = new UserData
                {
                    ServiceRole = ServiceRoleConstants.Approved,
                    Organisations = [new Organisation { Id = Guid.NewGuid(), OrganisationRole = OrganisationRoles.Producer }]
                },
                PrnSession = prnSession
            }));
}
