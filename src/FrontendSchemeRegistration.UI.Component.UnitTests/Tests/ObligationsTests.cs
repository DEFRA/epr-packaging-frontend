namespace FrontendSchemeRegistration.UI.Component.UnitTests.Tests;

using System.Net;
using System.Text;
using Application.DTOs.ComplianceScheme;
using Application.Enums;
using Constants;
using EPR.Common.Authorization.Models;
using EPR.Common.Authorization.Models;
using Extensions;
using FluentAssertions;
using Infrastructure;
using MockServer.WebApi;
using NUnit.Framework;
using Sessions;

public class ObligationsTests
{
    private ComponentTestContext Context { get; } = new() { RedirectToCdp = false };
    private Dictionary<string, Action<SessionStore>> Session { get; } = new();

    [SetUp]
    public void SetUp()
    {
        Context.SetUp(
            overrideSession: true,
            additionalConfig: new Dictionary<string, string?>
            {
                { "FeatureManagement:ShowDecemberWaste", "true" }
            });


        Session.TryAdd("/report-data/accept-bulk", sessionStore =>
        {
            sessionStore.Session.Set(nameof(FrontendSchemeRegistrationSession),
                Encoding.UTF8.GetBytes(System.Text.Json.JsonSerializer.Serialize(new FrontendSchemeRegistrationSession
                {
                    PrnSession = new PrnSession
                    {
                        SelectedPrnIds =
                        [
                            new Guid("00000000-0000-0000-0000-000000000001"),
                            new Guid("00000000-0000-0000-0000-000000000003"),
                        ]
                    }
                })));
        });
        Session.TryAdd("/report-data/accepted-prns", sessionStore =>
        {
            sessionStore.Session.Set(nameof(FrontendSchemeRegistrationSession),
                Encoding.UTF8.GetBytes(System.Text.Json.JsonSerializer.Serialize(new FrontendSchemeRegistrationSession
                {
                    PrnSession = new PrnSession
                    {
                        SelectedPrnIds =
                        [
                            new Guid("00000000-0000-0000-0000-000000000005"),
                            new Guid("00000000-0000-0000-0000-000000000006"),
                        ]
                    }
                })));
        });
    }


    [TestCase("/report-data/view-awaiting-acceptance-alt", Language.English)]
    [TestCase("/report-data/view-awaiting-acceptance-alt", Language.Welsh)]
    [TestCase("/report-data/view-awaiting-acceptance", Language.English)]
    [TestCase("/report-data/view-awaiting-acceptance", Language.Welsh)]
    [TestCase("/report-data/accept-prn/00000000-0000-0000-0000-000000000001", Language.English)]
    [TestCase("/report-data/accept-prn/00000000-0000-0000-0000-000000000001", Language.Welsh)]
    [TestCase("/report-data/accept-prn/00000000-0000-0000-0000-000000000003", Language.English)]
    [TestCase("/report-data/accept-prn/00000000-0000-0000-0000-000000000003", Language.Welsh)]
    [TestCase("/report-data/accepted-prn/00000000-0000-0000-0000-000000000005", Language.English)]
    [TestCase("/report-data/accepted-prn/00000000-0000-0000-0000-000000000005", Language.Welsh)]
    [TestCase("/report-data/accept-bulk", Language.English)]
    [TestCase("/report-data/accept-bulk", Language.Welsh)]
    [TestCase("/report-data/accepted-prns", Language.English)]
    [TestCase("/report-data/accepted-prns", Language.Welsh)]
    [TestCase("/report-data/download-prns-csv", Language.English)]
    [TestCase("/report-data/download-prns-csv", Language.Welsh)]
    [TestCase("/report-data/selected-prn/00000000-0000-0000-0000-000000000001", Language.English)]
    [TestCase("/report-data/selected-prn/00000000-0000-0000-0000-000000000001", Language.Welsh)]
    [TestCase("/report-data/selected-prn/00000000-0000-0000-0000-000000000002", Language.English)]
    [TestCase("/report-data/selected-prn/00000000-0000-0000-0000-000000000002", Language.Welsh)]
    [TestCase("/report-data/selected-prn/00000000-0000-0000-0000-000000000005", Language.English)]
    [TestCase("/report-data/selected-prn/00000000-0000-0000-0000-000000000005", Language.Welsh)]
    public async Task WhenPrnsArePresent_ShouldLocalizeAsExpected(string path, string language)
    {
        if (path.StartsWith("/report-data/accept-prn/"))
        {
            Context.Dispose();
            Context.SetUp(
                overrideSession: true,
                additionalConfig: new Dictionary<string, string?>
                {
                    { "FeatureManagement:ShowDecemberWaste", "false" }
                });
        }

        await Context.Client.AuthenticateDefaultUser();

        var sessionStore = Context.GetSessionStore();
        if (Session.TryGetValue(path, out var value))
            value(sessionStore);
        sessionStore.Session.Set(Language.SessionLanguageKey, Encoding.UTF8.GetBytes(language));

        var response = await Context.Client.GetAsync(path);
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var content = await response.Content.ReadAsStringAsync();
        if (path.EndsWith("csv"))
            await Verify(content, VerifyCsv.Extension).UseParameters(path, language).DontScrubDateTimes();
        else
            await Verify(content, VerifyHtml.Extension, VerifyHtml.DefaultSettings)
                .ScrubCommonHtmlNodes()
                .UseParameters(path, language);
    }

    [TestCase("/report-data/selected-prn/00000000-0000-0000-0000-000000000005", Language.English)]
    [TestCase("/report-data/selected-prn/00000000-0000-0000-0000-000000000005", Language.Welsh)]
    [TestCase("/report-data/accepted-prn/00000000-0000-0000-0000-000000000005", Language.English)]
    [TestCase("/report-data/accepted-prn/00000000-0000-0000-0000-000000000005", Language.Welsh)]
    public async Task WhenDecemberWasteDisabled_ShouldHideAcceptedTowardsObligationYear(string path, string language)
    {
        Context.Dispose();
        Context.SetUp(
            overrideSession: true,
            additionalConfig: new Dictionary<string, string?>
            {
                { "FeatureManagement:ShowDecemberWaste", "false" }
            });

        await Context.Client.AuthenticateDefaultUser();

        var sessionStore = Context.GetSessionStore();
        sessionStore.Session.Set(Language.SessionLanguageKey, Encoding.UTF8.GetBytes(language));

        var response = await Context.Client.GetAsync(path);
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var content = await response.Content.ReadAsStringAsync();
        await Verify(content, VerifyHtml.Extension, VerifyHtml.DefaultSettings)
            .ScrubCommonHtmlNodes()
            .UseParameters(path, language);
    }

    [TestCase("/report-data/selected-prn/00000000-0000-0000-0000-000000000005", Language.English)]
    [TestCase("/report-data/selected-prn/00000000-0000-0000-0000-000000000005", Language.Welsh)]
    [TestCase("/report-data/accepted-prn/00000000-0000-0000-0000-000000000005", Language.English)]
    [TestCase("/report-data/accepted-prn/00000000-0000-0000-0000-000000000005", Language.Welsh)]
    public async Task WhenDecemberWasteEnabled_ShouldShowAcceptedTowardsObligationYear(string path, string language)
    {
        Context.Dispose();
        Context.SetUp(
            overrideSession: true,
            additionalConfig: new Dictionary<string, string?>
            {
                { "FeatureManagement:ShowDecemberWaste", "true" }
            });

        await Context.Client.AuthenticateDefaultUser();

        var sessionStore = Context.GetSessionStore();
        sessionStore.Session.Set(Language.SessionLanguageKey, Encoding.UTF8.GetBytes(language));

        var response = await Context.Client.GetAsync(path);
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var content = await response.Content.ReadAsStringAsync();
        await Verify(content, VerifyHtml.Extension, VerifyHtml.DefaultSettings)
            .ScrubCommonHtmlNodes()
            .UseParameters(path, language);
    }

    [TestCase("/report-data/accept-prn/00000000-0000-0000-0000-000000000001", Language.English)]
    [TestCase("/report-data/accept-prn/00000000-0000-0000-0000-000000000003", Language.English)]
    public async Task WhenMultiYearObligationsEnabled_ShouldShowConfirmHeading(string path, string language)
    {
        Context.Dispose();
        Context.SetUp(
            overrideSession: true,
            additionalConfig: new Dictionary<string, string?>
            {
                { "FeatureManagement:ShowMultiYearObligations", "true" }
            });

        await Context.Client.AuthenticateDefaultUser();

        var sessionStore = Context.GetSessionStore();
        sessionStore.Session.Set(Language.SessionLanguageKey, Encoding.UTF8.GetBytes(language));

        var response = await Context.Client.GetAsync(path);
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var content = await response.Content.ReadAsStringAsync();
        await Verify(content, VerifyHtml.Extension, VerifyHtml.DefaultSettings)
            .ScrubCommonHtmlNodes()
            .UseParameters(path, language);
    }

    [Test]
    public async Task WhenAllPrnsAreDecemberWasteOutsideFlashWindow_ShouldStillShowAcceptSelectedButton()
    {
        Context.Dispose();
        Context.SetUp(
            overrideSession: true,
            additionalConfig: new Dictionary<string, string?>
            {
                { "FeatureManagement:ShowDecemberWaste", "true" }
            },
            webApiOptions: new WebApiOptions
            {
                PrnSearchData = WebApiOptions.PrnSearchDataType.AllDecemberWasteOutsideFlashWindow
            });

        await Context.Client.AuthenticateDefaultUser();

        var response = await Context.Client.GetAsync("/report-data/view-awaiting-acceptance-alt");
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var content = await response.Content.ReadAsStringAsync();

        // Every PRN on the page is editable and December Waste, but issued outside the Dec/Jan flash
        // window, so checkboxes should render (not flash-only links)...
        content.Should().Contain("type=\"checkbox\"");
        content.Should().NotContain("december-waste-flash-row");

        // ...and the bulk accept button must still be shown, since there are selectable PRNs on the page.
        content.Should().Contain("Accept selected PRNs and PERNs");
    }

    [TestCase(Language.English)]
    [TestCase(Language.Welsh)]
    public async Task WhenCsocEnabled_ShouldShowObligationsHomePartial(string language)
    {
        Context.Dispose();
        Context.SetUp(
            overrideSession: true,
            additionalConfig: new Dictionary<string, string?>
            {
                { "FeatureManagement:CsocEnabled", "true" }
            });

        await Context.Client.AuthenticateDefaultUser();

        var sessionStore = Context.GetSessionStore();
        sessionStore.Session.Set(nameof(FrontendSchemeRegistrationSession),
            Encoding.UTF8.GetBytes(System.Text.Json.JsonSerializer.Serialize(new FrontendSchemeRegistrationSession
            {
                UserData = new UserData
                {
                    ServiceRole = "Approved Person",
                    Organisations =
                    [
                        new Organisation
                        {
                            Id = new Guid("00000000-0000-0000-0000-000000000009"),
                            OrganisationRole = "Producer"
                        }
                    ]
                }
            })));
        sessionStore.Session.Set(Language.SessionLanguageKey, Encoding.UTF8.GetBytes(language));

        var response = await Context.Client.GetAsync("/report-data/manage-your-recycling-obligations");
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var content = await response.Content.ReadAsStringAsync();
        await Verify(content, VerifyHtml.Extension, VerifyHtml.DefaultSettings)
            .ScrubCommonHtmlNodes()
            .UseParameters(language);
    }

    [TestCase(Language.English)]
    [TestCase(Language.Welsh)]
    public async Task WhenMultiYearObligationsEnabled_AcceptedPrn_ShouldShowUpdatedConfirmationText(string language)
    {
        Context.Dispose();
        Context.SetUp(
            overrideSession: true,
            additionalConfig: new Dictionary<string, string?>
            {
                { "FeatureManagement:ShowDecemberWaste", "true" },
                { "FeatureManagement:ShowMultiYearObligations", "true" }
            });

        await Context.Client.AuthenticateDefaultUser();

        var sessionStore = Context.GetSessionStore();
        sessionStore.Session.Set(Language.SessionLanguageKey, Encoding.UTF8.GetBytes(language));

        var response = await Context.Client.GetAsync("/report-data/accepted-prn/00000000-0000-0000-0000-000000000005");
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var content = await response.Content.ReadAsStringAsync();
        await Verify(content, VerifyHtml.Extension, VerifyHtml.DefaultSettings)
            .ScrubCommonHtmlNodes()
            .UseParameters(language);
    }

    [TestCase(Language.English)]
    [TestCase(Language.Welsh)]
    public async Task WhenMultiYearObligationsEnabled_AcceptedPrns_ShouldShowUpdatedConfirmationText(string language)
    {
        await AssertAcceptedPrnsMultiYearConfirmationAsync(
            language,
            [
                new Guid("00000000-0000-0000-0000-000000000005"),
                new Guid("00000000-0000-0000-0000-000000000006"),
            ]);
    }

    [TestCase(Language.English)]
    [TestCase(Language.Welsh)]
    public async Task WhenMultiYearObligationsEnabled_AcceptedPrns_SinglePrn_ShouldShowOneNoteHeading(string language)
    {
        Context.Dispose();
        Context.SetUp(
            overrideSession: true,
            additionalConfig: new Dictionary<string, string?>
            {
                { "FeatureManagement:ShowDecemberWaste", "true" },
                { "FeatureManagement:ShowMultiYearObligations", "true" }
            });

        await Context.Client.AuthenticateDefaultUser();

        var sessionStore = Context.GetSessionStore();
        sessionStore.Session.Set(nameof(FrontendSchemeRegistrationSession),
            Encoding.UTF8.GetBytes(System.Text.Json.JsonSerializer.Serialize(new FrontendSchemeRegistrationSession
            {
                PrnSession = new PrnSession
                {
                    SelectedPrnIds = [new Guid("00000000-0000-0000-0000-000000000005")]
                }
            })));
        sessionStore.Session.Set(Language.SessionLanguageKey, Encoding.UTF8.GetBytes(language));

        var response = await Context.Client.GetAsync("/report-data/accepted-prns");
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var content = await response.Content.ReadAsStringAsync();
        content.Should().Contain(language == Language.Welsh
            ? "Rydych chi wedi derbyn un PRN tuag at eich rhwymedigaethau ailgylchu 2026"
            : "accepted one PRN towards your 2026 recycling obligations");
        content.Should().Contain("govuk-button--secondary");
        content.Should().NotContain("What happens next");
    }

    [TestCase(Language.English)]
    [TestCase(Language.Welsh)]
    public async Task WhenMultiYearObligationsEnabled_AcceptedPrns_MixedNotes_ShouldShowMixHeading(string language)
    {
        Context.Dispose();
        Context.SetUp(
            overrideSession: true,
            additionalConfig: new Dictionary<string, string?>
            {
                { "FeatureManagement:ShowDecemberWaste", "true" },
                { "FeatureManagement:ShowMultiYearObligations", "true" }
            });

        await Context.Client.AuthenticateDefaultUser();

        var sessionStore = Context.GetSessionStore();
        sessionStore.Session.Set(nameof(FrontendSchemeRegistrationSession),
            Encoding.UTF8.GetBytes(System.Text.Json.JsonSerializer.Serialize(new FrontendSchemeRegistrationSession
            {
                PrnSession = new PrnSession
                {
                    SelectedPrnIds =
                    [
                        new Guid("00000000-0000-0000-0000-000000000005"),
                        new Guid("00000000-0000-0000-0000-000000000007"),
                    ]
                }
            })));
        sessionStore.Session.Set(Language.SessionLanguageKey, Encoding.UTF8.GetBytes(language));

        var response = await Context.Client.GetAsync("/report-data/accepted-prns");
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var content = await response.Content.ReadAsStringAsync();
        content.Should().Contain(language == Language.Welsh
            ? "Rydych chi wedi derbyn 2 PRNs a PERNs tuag at eich rhwymedigaethau ailgylchu 2026"
            : "accepted 2 PRNs and PERNs towards your 2026 recycling obligations");
        content.Should().Contain(language == Language.Welsh
            ? "wedi’u derbyniwyd at eich rhwymedigaeth ailgylchu ar gyfer"
            : "accepted towards your recycling obligation for");
        content.Should().Contain("govuk-button--secondary");
    }

    private async Task AssertAcceptedPrnsMultiYearConfirmationAsync(string language, Guid[] selectedPrnIds)
    {
        Context.Dispose();
        Context.SetUp(
            overrideSession: true,
            additionalConfig: new Dictionary<string, string?>
            {
                { "FeatureManagement:ShowDecemberWaste", "true" },
                { "FeatureManagement:ShowMultiYearObligations", "true" }
            });

        await Context.Client.AuthenticateDefaultUser();

        var sessionStore = Context.GetSessionStore();
        sessionStore.Session.Set(nameof(FrontendSchemeRegistrationSession),
            Encoding.UTF8.GetBytes(System.Text.Json.JsonSerializer.Serialize(new FrontendSchemeRegistrationSession
            {
                PrnSession = new PrnSession
                {
                    SelectedPrnIds = selectedPrnIds.ToList()
                }
            })));
        sessionStore.Session.Set(Language.SessionLanguageKey, Encoding.UTF8.GetBytes(language));

        var response = await Context.Client.GetAsync("/report-data/accepted-prns");
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var content = await response.Content.ReadAsStringAsync();
        await Verify(content, VerifyHtml.Extension, VerifyHtml.DefaultSettings)
            .ScrubCommonHtmlNodes()
            .UseParameters(language);
    }

    [TearDown]
    public void TearDown()
    {
        Context.Dispose();
    }
}

