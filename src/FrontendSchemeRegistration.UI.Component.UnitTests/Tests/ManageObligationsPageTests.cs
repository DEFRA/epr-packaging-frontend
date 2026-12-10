namespace FrontendSchemeRegistration.UI.Component.UnitTests.Tests;

using System.Net;
using System.Text.Json;
using Application.Constants;
using Application.DTOs.ComplianceScheme;
using Application.Enums;
using Constants;
using Extensions;
using FluentAssertions;
using Infrastructure;
using Microsoft.AspNetCore.Http;
using MockServer.WebApi;
using Sessions;
using UI.Sessions;

public class ManageObligationsPageTests
{
    private const string ObligationsHomePath = "/report-data/manage-your-recycling-obligations";
    private const string CdpBaseAddress = "https://understanding-obligations";

    private ComponentTestContext Context { get; } = new();

    [TestCase(true, true)]
    [TestCase(true, false)]
    [TestCase(false, true)]
    [TestCase(false, false)]
    public async Task AsDirectProducer_RedirectsToTheCdpObligationsPage(bool showMultiYearObligations, bool showPrnsOnCdp)
    {
        SetUp(OrganisationRoles.Producer, showMultiYearObligations, showPrnsOnCdp);
        await Context.Client.AuthenticateDefaultUser();

        var response = await Context.Client.GetAsync(ObligationsHomePath);

        response.StatusCode.Should().Be(HttpStatusCode.Found);
        response.Headers.Location!.ToString().Should()
            .MatchRegex($"^{CdpBaseAddress}/producer/[0-9a-f-]{{36}}/obligations$");
    }

    [TestCase(true, true)]
    [TestCase(true, false)]
    [TestCase(false, true)]
    [TestCase(false, false)]
    public async Task AsComplianceScheme_RedirectsToTheChosenSchemesCdpObligationsPage(bool showMultiYearObligations, bool showPrnsOnCdp)
    {
        SetUp(OrganisationRoles.ComplianceScheme, showMultiYearObligations, showPrnsOnCdp);
        await Context.Client.AuthenticateDefaultUser();
        ChooseScheme();

        var response = await Context.Client.GetAsync(ObligationsHomePath);

        response.StatusCode.Should().Be(HttpStatusCode.Found);
        response.Headers.Location!.ToString().Should()
            .Be($"{CdpBaseAddress}/cso/{Accounts.ComplianceSchemeId}/obligations");
    }

    [TestCase(2026)]
    [TestCase(2027)]
    public async Task WithAYearInTheAddress_RedirectsForThatYear(int year)
    {
        SetUp(OrganisationRoles.ComplianceScheme);
        await Context.Client.AuthenticateDefaultUser();
        ChooseScheme();

        var response = await Context.Client.GetAsync($"{ObligationsHomePath}?year={year}");

        response.StatusCode.Should().Be(HttpStatusCode.Found);
        response.Headers.Location!.ToString().Should()
            .Be($"{CdpBaseAddress}/cso/{Accounts.ComplianceSchemeId}/obligations?year={year}");
    }

    [Test]
    public async Task InWelsh_RedirectsToTheCdpObligationsPageInWelsh()
    {
        SetUp(OrganisationRoles.ComplianceScheme);
        await Context.Client.AuthenticateDefaultUser();
        ChooseScheme();
        Context.GetSessionStore().Session.SetString(Language.SessionLanguageKey, Language.Welsh);

        var response = await Context.Client.GetAsync(ObligationsHomePath);

        response.StatusCode.Should().Be(HttpStatusCode.Found);
        response.Headers.Location!.ToString().Should()
            .Be($"{CdpBaseAddress}/cso/{Accounts.ComplianceSchemeId}/obligations?lang=cy");
    }

    [TearDown]
    public void TearDown()
    {
        Context.Dispose();
    }

    private void SetUp(string organisationRole, bool showMultiYearObligations = true, bool showPrnsOnCdp = true)
    {
        Context.SetUp(
            overrideSession: true,
            additionalConfig: new Dictionary<string, string?>
            {
                { "FeatureManagement:ShowMultiYearObligations", showMultiYearObligations.ToString().ToLowerInvariant() },
                { "FeatureManagement:ShowPrnsOnCdp", showPrnsOnCdp.ToString().ToLowerInvariant() }
            },
            new WebApiOptions { ServiceRole = ServiceRoleConstants.Approved, OrganisationRole = organisationRole });
    }

    private void ChooseScheme() =>
        Context.GetSessionStore().Session.Set(
            nameof(FrontendSchemeRegistrationSession),
            JsonSerializer.SerializeToUtf8Bytes(new FrontendSchemeRegistrationSession
            {
                RegistrationSession = new RegistrationSession
                {
                    SelectedComplianceScheme = new ComplianceSchemeDto { Id = Accounts.ComplianceSchemeId }
                }
            }));
}
