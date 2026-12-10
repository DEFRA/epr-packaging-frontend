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

    private ComponentTestContext Context { get; } = new() { RedirectToCdp = false };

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

    [TestCase("cy", "en", "Search PRNs and PERNs")]
    [TestCase("en", "cy", "Chwilio PRNs a PERNs")]
    public async Task SelectingTheOtherLanguage_OnASearchOpenedWithLang_ShowsItAndKeepsTheRestOfTheQuery(
        string opened, string selected, string expectedHeading)
    {
        SetUp(showPrnsOnCdp: true);
        await Context.Client.AuthenticateDefaultUser();
        var page = await (await Context.Client.GetAsync($"{SearchPath}?year=2026&lang={opened}")).Content.ReadAsStringAsync();
        var switcherLink = WebUtility.HtmlDecode(
            Regex.Match(page, $"href=\"([^\"]*culture={selected}[^\"]*)\"").Groups[1].Value);

        var returnTo = (await Context.Client.GetAsync(switcherLink)).Headers.Location!.ToString();
        var switched = await (await Context.Client.GetAsync(returnTo)).Content.ReadAsStringAsync();
        var next = await (await Context.Client.GetAsync(SearchPath)).Content.ReadAsStringAsync();

        returnTo.Should().Be($"{SearchPath}?year=2026");
        switched.Should().Contain(expectedHeading);
        next.Should().Contain(expectedHeading);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task ShowsNoBackLinkAndIgnoresAReturnUrl(bool showPrnsOnCdp)
    {
        const string returnUrl = "https://understanding-obligations/producer/abc/obligations?year=2026";
        SetUp(showPrnsOnCdp);
        await Context.Client.AuthenticateDefaultUser();

        var response = await Context.Client.GetAsync($"{SearchPath}?returnUrl={Uri.EscapeDataString(returnUrl)}");
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var content = await response.Content.ReadAsStringAsync();
        content.Should().NotContain("govuk-back-link");
        content.Should().NotContain("name=\"returnUrl\"");
        content.Should().NotContain($"href=\"{returnUrl}\"");
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task WithNoPrnsOrPerns_ShowsNoBackLink(bool showPrnsOnCdp)
    {
        SetUp(showPrnsOnCdp, WebApiOptions.PrnSearchDataType.None);
        await Context.Client.AuthenticateDefaultUser();

        var response = await Context.Client.GetAsync(SearchPath);
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var content = await response.Content.ReadAsStringAsync();
        content.Should().Contain("You have no PRNs or PERNs issued to your");
        content.Should().NotContain("govuk-back-link");
    }

    [TearDown]
    public void TearDown()
    {
        Context.Dispose();
    }

    private void SetUp(bool showPrnsOnCdp, WebApiOptions.PrnSearchDataType prnSearchData = WebApiOptions.PrnSearchDataType.Default)
    {
        Context.SetUp(
            overrideSession: true,
            additionalConfig: new Dictionary<string, string?>
            {
                { "FeatureManagement:ShowPrn", "true" },
                { "FeatureManagement:ShowPrnsOnCdp", showPrnsOnCdp.ToString().ToLowerInvariant() }
            },
            new WebApiOptions { ServiceRole = ServiceRoleConstants.Approved, PrnSearchData = prnSearchData });
    }
}
