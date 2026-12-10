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

    [TestCase(ServiceRoleConstants.Approved)]
    [TestCase(ServiceRoleConstants.Delegated)]
    [TestCase(ServiceRoleConstants.Basic)]
    public async Task ObligationsPage_RedirectsToCdp_ForEveryServiceRole(string serviceRole)
    {
        SetUp(csocEnabled: true, serviceRole: serviceRole);
        await Context.Client.AuthenticateDefaultUser();
        SetSession(Context.GetSessionStore(), serviceRole);

        var response = await Context.Client.GetAsync("/report-data/manage-your-recycling-obligations");

        response.StatusCode.Should().Be(HttpStatusCode.Found);
        response.Headers.Location!.ToString().Should()
            .Be($"https://understanding-obligations/cso/{Accounts.ComplianceSchemeId}/obligations");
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

    private static void SetSession(SessionStore sessionStore, string serviceRole)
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
                            OrganisationRole = "Producer"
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