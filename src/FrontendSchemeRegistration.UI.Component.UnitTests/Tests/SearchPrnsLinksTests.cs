namespace FrontendSchemeRegistration.UI.Component.UnitTests.Tests;

using System.Net;
using System.Text.RegularExpressions;
using Application.Constants;
using Application.Enums;
using Extensions;
using FluentAssertions;
using Infrastructure;
using MockServer.WebApi;

public class SearchPrnsLinksTests
{
    private const string SearchPath = "/report-data/view-awaiting-acceptance";
    private const string AwaitingAcceptanceNoteId = "00000000-0000-0000-0000-000000000001";
    private const string AcceptedNoteId = "00000000-0000-0000-0000-000000000005";

    private ComponentTestContext Context { get; } = new();

    [Test]
    public async Task WhenShowPrnsOnCdpEnabled_NoteNumbersLinkToTheEprNextGenPrnPageForTheYear()
    {
        SetUp(showPrnsOnCdp: true);
        await Context.Client.AuthenticateDefaultUser();

        var response = await Context.Client.GetAsync(SearchPath);
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var content = await response.Content.ReadAsStringAsync();
        foreach (var noteId in new[] { AwaitingAcceptanceNoteId, AcceptedNoteId })
        {
            content.Should().MatchRegex(
                $"href=\"https://understanding-obligations/(producer|cso)/[0-9a-f-]{{36}}/prns/{noteId}\\?year=[0-9]{{4}}&amp;from=search\"");
            content.Should().NotContain($"href=\"/report-data/{PagePaths.Prns.ShowSelected}/{noteId}\"");
        }
    }

    [Test]
    public async Task WhenShowPrnsOnCdpDisabled_NoteNumbersKeepThePackagingPrnPage()
    {
        SetUp(showPrnsOnCdp: false);
        await Context.Client.AuthenticateDefaultUser();

        var response = await Context.Client.GetAsync(SearchPath);
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var content = await response.Content.ReadAsStringAsync();
        content.Should().Contain($"href=\"/report-data/{PagePaths.Prns.ShowSelected}/{AwaitingAcceptanceNoteId}\"");
        content.Should().Contain($"href=\"/report-data/{PagePaths.Prns.ShowSelected}/{AcceptedNoteId}\"");
        content.Should().NotContain("understanding-obligations/producer/");
        content.Should().NotContain("understanding-obligations/cso/");
    }

    [Test]
    public async Task WithLangInTheQuery_ShowsTheSearchInWelshAndKeepsWelshForTheNextPage()
    {
        SetUp(showPrnsOnCdp: true);
        await Context.Client.AuthenticateDefaultUser();

        var welsh = await (await Context.Client.GetAsync($"{SearchPath}?lang=cy")).Content.ReadAsStringAsync();
        var next = await (await Context.Client.GetAsync(SearchPath)).Content.ReadAsStringAsync();

        welsh.Should().Contain("Chwilio PRNs a PERNs");
        next.Should().Contain("Chwilio PRNs a PERNs");
    }

    [Test]
    public async Task WithAnAllowedReturnUrl_BackSearchAndClearAllLeadBackToIt()
    {
        const string returnUrl = "https://understanding-obligations/producer/abc/obligations?year=2026";
        SetUp(showPrnsOnCdp: true);
        await Context.Client.AuthenticateDefaultUser();

        var response = await Context.Client.GetAsync($"{SearchPath}?returnUrl={Uri.EscapeDataString(returnUrl)}");
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var content = await response.Content.ReadAsStringAsync();
        content.Should().MatchRegex($"class=\"govuk-back-link\"[^>]*href=\"{Regex.Escape(returnUrl)}\"|href=\"{Regex.Escape(returnUrl)}\"[^>]*class=\"govuk-back-link\"");
        content.Should().Contain($"name=\"returnUrl\" value=\"{returnUrl}\"");
        content.Should().Contain($"href=\"{SearchPath}?returnUrl={Uri.EscapeDataString(returnUrl)}\"");
    }

    [Test]
    public async Task WithTheReturnUrlRepeated_NeverLinksBackToAnotherHost()
    {
        const string allowed = "https://understanding-obligations/producer/abc/obligations?year=2026";
        SetUp(showPrnsOnCdp: true);
        await Context.Client.AuthenticateDefaultUser();

        var response = await Context.Client.GetAsync(
            $"{SearchPath}?returnUrl={Uri.EscapeDataString(allowed)}&returnUrl={Uri.EscapeDataString("https://evil.example/phish")}");
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var content = await response.Content.ReadAsStringAsync();
        var backLink = Regex.Match(content, "<a[^>]*govuk-back-link[^>]*>").Value;
        backLink.Should().NotBeEmpty();
        backLink.Should().MatchRegex("href=\"(https://understanding-obligations/|/report-data/)");
        content.Should().NotContain("href=\"https://evil.example");
    }

    [Test]
    public async Task WhenShowPrnsOnCdpDisabled_IgnoresTheReturnUrl()
    {
        const string returnUrl = "https://understanding-obligations/producer/abc/obligations?year=2026";
        SetUp(showPrnsOnCdp: false);
        await Context.Client.AuthenticateDefaultUser();

        var content = await (await Context.Client.GetAsync(
            $"{SearchPath}?returnUrl={Uri.EscapeDataString(returnUrl)}")).Content.ReadAsStringAsync();

        content.Should().NotContain($"href=\"{returnUrl}\"");
        content.Should().NotContain("name=\"returnUrl\"");
        content.Should().Contain($"href=\"/report-data/{PagePaths.Prns.ObligationsHome}\"");
    }

    [Test]
    public async Task WithAReturnUrlOnAnotherHost_KeepsTheUsualBackLink()
    {
        SetUp(showPrnsOnCdp: true);
        await Context.Client.AuthenticateDefaultUser();

        var content = await (await Context.Client.GetAsync(
            $"{SearchPath}?returnUrl={Uri.EscapeDataString("https://evil.example/phish")}")).Content.ReadAsStringAsync();

        content.Should().NotContain("href=\"https://evil.example");
        content.Should().NotContain("name=\"returnUrl\"");
        content.Should().Contain($"href=\"/report-data/{PagePaths.Prns.ObligationsHome}\"");
    }

    [TearDown]
    public void TearDown()
    {
        Context.Dispose();
    }

    private void SetUp(bool showPrnsOnCdp)
    {
        Context.SetUp(
            overrideSession: true,
            additionalConfig: new Dictionary<string, string?>
            {
                { "FeatureManagement:ShowPrn", "true" },
                { "FeatureManagement:ShowPrnsOnCdp", showPrnsOnCdp.ToString().ToLowerInvariant() }
            },
            new WebApiOptions { ServiceRole = ServiceRoleConstants.Approved });
    }
}
