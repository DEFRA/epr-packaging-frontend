namespace FrontendSchemeRegistration.UI.Component.UnitTests.Tests;

using System.Net;
using System.Text;
using AngleSharp.Dom;
using Application.DTOs.ComplianceScheme;
using Application.Enums;
using Constants;
using EPR.Common.Authorization.Models;
using Extensions;
using FluentAssertions;
using Infrastructure;
using MockServer.WebApi;
using Sessions;
using VerifyTests.AngleSharp;

public class CsocTests
{
    internal static readonly Guid TestOrganisationId =
        Guid.Parse("b6f76437-65b6-4ed2-a7d5-c50e9af76201");

    private ComponentTestContext Context { get; } = new();

    [TestCase("/report-data/home-compliance-scheme", Language.English, true, ServiceRoleConstants.Approved)]
    [TestCase("/report-data/home-compliance-scheme", Language.English, true, ServiceRoleConstants.Delegated)]
    [TestCase("/report-data/home-compliance-scheme", Language.Welsh, true, ServiceRoleConstants.Approved)]
    [TestCase("/report-data/home-compliance-scheme", Language.English, false, ServiceRoleConstants.Approved)]
    [TestCase("/report-data/home-compliance-scheme", Language.Welsh, false, ServiceRoleConstants.Approved)]
    [TestCase("/report-data/manage-your-recycling-obligations", Language.English, true, ServiceRoleConstants.Approved)]
    [TestCase("/report-data/manage-your-recycling-obligations", Language.English, true, ServiceRoleConstants.Delegated)]
    [TestCase("/report-data/manage-your-recycling-obligations", Language.Welsh, true, ServiceRoleConstants.Approved)]
    [TestCase("/report-data/manage-your-recycling-obligations", Language.English, false, ServiceRoleConstants.Approved)]
    [TestCase("/report-data/manage-your-recycling-obligations", Language.Welsh, false, ServiceRoleConstants.Approved)]
    public async Task WhenCsocEnabledOrDisabled_ShouldLocalizeAsExpected(string path, string language, bool csocEnabled, string serviceRole)
    {
        SetUp(csocEnabled, serviceRole: serviceRole);
        await Context.Client.AuthenticateDefaultUser();

        var sessionStore = Context.GetSessionStore();
        sessionStore.Session.Set(Language.SessionLanguageKey, Encoding.UTF8.GetBytes(language));
        SetSession(sessionStore, serviceRole);

        var response = await Context.Client.GetAsync(path);
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var content = await response.Content.ReadAsStringAsync();
        await Verify(content, VerifyHtml.Extension, VerifyHtml.DefaultSettings)
            .ScrubComplianceSchemeId()
            .ScrubWasteObligationsUrls()
            .ScrubCommonHtmlNodes()
            .UseParameters(path, language, csocEnabled, serviceRole.Replace(" ", ""));
    }

    [TestCase("/report-data/home-compliance-scheme")]
    [TestCase("/report-data/manage-your-recycling-obligations")]
    public async Task WhenBasicUser_ShouldHidePrivilegedContent(string path)
    {
        SetUp(csocEnabled: true, serviceRole: ServiceRoleConstants.Basic);
        await Context.Client.AuthenticateDefaultUser();

        var sessionStore = Context.GetSessionStore();
        SetSession(sessionStore, ServiceRoleConstants.Basic);

        var response = await Context.Client.GetAsync(path);
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var content = await response.Content.ReadAsStringAsync();
        await Verify(content, VerifyHtml.Extension, VerifyHtml.DefaultSettings)
            .ScrubComplianceSchemeId()
            .ScrubWasteObligationsUrls()
            .ScrubCommonHtmlNodes()
            .UseParameters(path);
    }

    [Test]
    public async Task WhenNoObligationData_ShouldHideSubmissionTile()
    {
        SetUp(
            csocEnabled: true,
            obligationData: WebApiOptions.ObligationDataType.NoDataYet,
            serviceRole: ServiceRoleConstants.Basic);
        await Context.Client.AuthenticateDefaultUser();

        var sessionStore = Context.GetSessionStore();
        SetSession(sessionStore, ServiceRoleConstants.Basic);

        var response = await Context.Client.GetAsync("/report-data/manage-your-recycling-obligations");
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var content = await response.Content.ReadAsStringAsync();
        await Verify(content, VerifyHtml.Extension, VerifyHtml.DefaultSettings)
            .ScrubComplianceSchemeId()
            .ScrubWasteObligationsUrls()
            .ScrubCommonHtmlNodes();
    }

    [Test]
    public async Task WhenDeclarationSubmitted_ShouldShowSubmittedTileHeading()
    {
        SetUp(
            csocEnabled: true,
            obligationData: WebApiOptions.ObligationDataType.Mixed,
            complianceDeclarationStatus: WebApiOptions.ComplianceDeclarationStatusType.Submitted);
        await Context.Client.AuthenticateDefaultUser();

        var sessionStore = Context.GetSessionStore();
        SetSession(sessionStore, ServiceRoleConstants.Approved);

        var response = await Context.Client.GetAsync("/report-data/manage-your-recycling-obligations");
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var content = await response.Content.ReadAsStringAsync();
        content.Should().Contain("View your certificate of compliance");
    }

    [Test]
    public async Task WhenDeclarationSubmitted_BasicUser_ShouldShowViewLink()
    {
        SetUp(
            csocEnabled: true,
            obligationData: WebApiOptions.ObligationDataType.Mixed,
            complianceDeclarationStatus: WebApiOptions.ComplianceDeclarationStatusType.Submitted,
            serviceRole: ServiceRoleConstants.Basic);
        await Context.Client.AuthenticateDefaultUser();

        var sessionStore = Context.GetSessionStore();
        SetSession(sessionStore, ServiceRoleConstants.Basic);

        var response = await Context.Client.GetAsync("/report-data/manage-your-recycling-obligations");
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var content = await response.Content.ReadAsStringAsync();
        content.Should().Contain("View your certificate of compliance");
        content.Should().MatchRegex(
            """<a class="govuk-link govuk-link--no-visited-state" href="[^"]+">View your certificate of compliance</a>""");
    }

    [Test]
    public async Task WhenDeclarationCancelled_ShouldShowCancelledTileHeading()
    {
        SetUp(
            csocEnabled: true,
            obligationData: WebApiOptions.ObligationDataType.Mixed,
            complianceDeclarationStatus: WebApiOptions.ComplianceDeclarationStatusType.Cancelled);
        await Context.Client.AuthenticateDefaultUser();

        var sessionStore = Context.GetSessionStore();
        SetSession(sessionStore, ServiceRoleConstants.Approved);

        var response = await Context.Client.GetAsync("/report-data/manage-your-recycling-obligations");
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var content = await response.Content.ReadAsStringAsync();
        content.Should().Contain("Resubmit your certificate of compliance");
    }

    [Test]
    public async Task WhenDeclarationStatusNotPresent_ShouldShowSubmitTileHeading()
    {
        SetUp(
            csocEnabled: true,
            obligationData: WebApiOptions.ObligationDataType.Mixed,
            complianceDeclarationStatus: WebApiOptions.ComplianceDeclarationStatusType.None);
        await Context.Client.AuthenticateDefaultUser();

        var sessionStore = Context.GetSessionStore();
        SetSession(sessionStore, ServiceRoleConstants.Approved);

        var response = await Context.Client.GetAsync("/report-data/manage-your-recycling-obligations");
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var content = await response.Content.ReadAsStringAsync();
        content.Should().Contain("Submit your certificate of compliance");
    }

    // The regulator is named as the Waste Obligations service names it: the plain name in the "Regulator" line, and
    // the name with "The" in front of it (except Natural Resources Wales and Welsh) at the start of a sentence.
    [TestCase(1, Language.English, "Environment Agency", "The Environment Agency")]
    [TestCase(2, Language.English, "Northern Ireland Environment Agency", "The Northern Ireland Environment Agency")]
    [TestCase(3, Language.English, "Scottish Environment Protection Agency", "The Scottish Environment Protection Agency")]
    [TestCase(4, Language.English, "Natural Resources Wales", "Natural Resources Wales")]
    [TestCase(1, Language.Welsh, "Asiantaeth yr Amgylchedd", "Asiantaeth yr Amgylchedd")]
    [TestCase(2, Language.Welsh, "Asiantaeth Amgylchedd Gogledd Iwerddon", "Asiantaeth Amgylchedd Gogledd Iwerddon")]
    [TestCase(3, Language.Welsh, "Asiantaeth Diogelu Amgylchedd yr Alban", "Asiantaeth Diogelu Amgylchedd yr Alban")]
    [TestCase(4, Language.Welsh, "Cyfoeth Naturiol Cymru", "Cyfoeth Naturiol Cymru")]
    [TestCase(null, Language.English, "", "The Regulator")]
    [TestCase(null, Language.Welsh, "", "Rheoleiddiwr")]
    public async Task WhenDeclarationCancelled_ShouldNameTheRegulatorOfTheOrganisationsNation(
        int? nationId,
        string language,
        string regulatorName,
        string regulatorNameAtStartOfSentence)
    {
        SetUp(
            csocEnabled: true,
            obligationData: WebApiOptions.ObligationDataType.Mixed,
            complianceDeclarationStatus: WebApiOptions.ComplianceDeclarationStatusType.Cancelled);
        await Context.Client.AuthenticateDefaultUser();

        var sessionStore = Context.GetSessionStore();
        SetSession(sessionStore, ServiceRoleConstants.Approved, nationId);
        sessionStore.Session.Set(Language.SessionLanguageKey, Encoding.UTF8.GetBytes(language));

        var response = await Context.Client.GetAsync("/report-data/manage-your-recycling-obligations");
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var content = System.Text.RegularExpressions.Regex.Replace(
            await response.Content.ReadAsStringAsync(),
            @"\s+",
            " ");

        if (nationId is not null)
        {
            content.Should().MatchRegex($":\\s*{System.Text.RegularExpressions.Regex.Escape(regulatorName)}\\s*</p>");
        }

        content.Should().NotContain("Environment Agency (");
        content.Should().NotContain("Asiantaeth yr Amgylchedd (");
        var cancelledSentence = language == Language.Welsh
            ? $"Mae {regulatorNameAtStartOfSentence} wedi canslo eich"
            : $"{regulatorNameAtStartOfSentence} cancelled your";
        content.Should().Contain($">{cancelledSentence}");
    }

    [TearDown]
    public void TearDown()
    {
        Context.Dispose();
    }

    private void SetUp(
        bool csocEnabled,
        WebApiOptions.ObligationDataType obligationData = WebApiOptions.ObligationDataType.Mixed,
        WebApiOptions.ComplianceDeclarationStatusType complianceDeclarationStatus = WebApiOptions.ComplianceDeclarationStatusType.None,
        string serviceRole = ServiceRoleConstants.Approved)
    {
        Context.SetUp(overrideSession: true, additionalConfig: new Dictionary<string, string?>
            {
                { "FeatureManagement:CsocEnabled", csocEnabled.ToString().ToLower() },
                { "FeatureManagement:ShowMultiYearObligations", "false" }
            },
            new WebApiOptions
            {
                ObligationData = obligationData,
                ComplianceDeclarationStatus = complianceDeclarationStatus,
                ServiceRole = serviceRole
            });
    }

    private static void SetSession(SessionStore sessionStore, string serviceRole, int? nationId = null)
    {
        sessionStore.Session.Set(nameof(FrontendSchemeRegistrationSession),
            Encoding.UTF8.GetBytes(System.Text.Json.JsonSerializer.Serialize(new FrontendSchemeRegistrationSession
            {
                UserData = new UserData
                {
                    ServiceRole = serviceRole,
                    Organisations =
                    [
                        new Organisation
                        {
                            Id = TestOrganisationId,
                            OrganisationRole = "Producer",
                            NationId = nationId
                        }
                    ]
                },
                RegistrationSession = new RegistrationSession
                {
                    SelectedComplianceScheme = new ComplianceSchemeDto
                    {
                        Id = Accounts.ComplianceSchemeId
                    }
                }
            })));
    }
}

public static class CsocTestsExtensions
{
    public static SettingsTask ScrubWasteObligationsUrls(this SettingsTask settings)
    {
        settings.PrettyPrintHtml(nodes =>
        {
            foreach (var node in nodes.QuerySelectorAll("a[href*='understanding-obligations/']"))
            {
                var href = node.GetAttribute("href");
                if (string.IsNullOrEmpty(href))
                    continue;

                node.SetAttribute(
                    "href",
                    href
                        .Replace(CsocTests.TestOrganisationId.ToString(), "[ScrubbedOrganisationId]")
                        .Replace(Accounts.ComplianceSchemeId.ToString(), "[ScrubbedSchemeId]"));
            }
        });

        return settings;
    }

    public static SettingsTask ScrubComplianceSchemeId(this SettingsTask settings)
    {
        settings.PrettyPrintHtml(nodes =>
        {
            foreach (var node in nodes.QuerySelectorAll("button[name=\"selectedComplianceSchemeId\"]"))
                node.Attributes.GetNamedItem("value").Value = "[Scrubbed]";
        });

        return settings;
    }
}