namespace FrontendSchemeRegistration.UI.Component.UnitTests.Tests;

using System.Net;
using Application.Constants;
using Application.Enums;
using Extensions;
using FluentAssertions;
using Infrastructure;
using MockServer.WebApi;

public class ManageRecyclingObligationsTileTests
{
    private const string ComplianceSchemeHomePath = "/report-data/home-compliance-scheme";
    private const string WasteObligationsChooseYearPath = "/obligations/choose-year";

    private ComponentTestContext Context { get; } = new();

    [Test]
    public async Task TileLinksToWasteObligationsChooseYear()
    {
        SetUp();
        await Context.Client.AuthenticateDefaultUser();

        var response = await Context.Client.GetAsync(ComplianceSchemeHomePath);
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var content = await response.Content.ReadAsStringAsync();
        content.Should().MatchRegex(
            $"href=\"https://understanding-obligations/cso/[0-9a-f-]{{36}}{WasteObligationsChooseYearPath}\"");
        content.Should().NotContain($"href=\"{PagePaths.Prns.ChooseYear}\"");
        content.Should().NotContain($"href=\"{PagePaths.Prns.ObligationsHome}\"");
    }

    [TearDown]
    public void TearDown()
    {
        Context.Dispose();
    }

    private void SetUp()
    {
        Context.SetUp(
            overrideSession: true,
            additionalConfig: new Dictionary<string, string?>
            {
                { "FeatureManagement:ShowPrn", "true" },
                { "Csoc:WasteObligationsBaseAddress", ConfigBuilder.WasteObligationsBaseAddress }
            },
            new WebApiOptions { ServiceRole = ServiceRoleConstants.Approved });
    }
}
