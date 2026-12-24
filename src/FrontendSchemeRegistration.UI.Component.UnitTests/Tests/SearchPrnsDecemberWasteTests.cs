namespace FrontendSchemeRegistration.UI.Component.UnitTests.Tests;

using System.Net;
using Application.Constants;
using Application.Enums;
using Extensions;
using FluentAssertions;
using Infrastructure;
using MockServer.WebApi;

public class SearchPrnsDecemberWasteTests
{
    private const string SearchPath = "/report-data/view-awaiting-acceptance";
    private const string FlashRow = "december-waste-flash-row";

    private ComponentTestContext Context { get; } = new();

    [Test]
    public async Task ShowsTheDecemberWasteFlash_ForAnAwaitingNoteInItsFlashWindow()
    {
        var content = await GetSearchPage(WebApiOptions.PrnSearchDataType.DecemberWasteInFlashWindow, "2026-12-15T12:00:00Z");

        content.Should().Contain(FlashRow);
        content.Should().Contain("Can be accepted towards 2026 or 2027");
    }

    [Test]
    public async Task ShowsNoDecemberWasteFlash_OutsideTheFlashWindow()
    {
        var content = await GetSearchPage(WebApiOptions.PrnSearchDataType.AllDecemberWasteOutsideFlashWindow, "2026-06-15T12:00:00Z");

        content.Should().NotContain(FlashRow);
    }

    [TearDown]
    public void TearDown()
    {
        Context.Dispose();
    }

    private async Task<string> GetSearchPage(WebApiOptions.PrnSearchDataType prnSearchData, string now)
    {
        Context.SetUp(
            overrideSession: true,
            additionalConfig: new Dictionary<string, string?>
            {
                { "FeatureManagement:ShowPrn", "true" },
                { "Csoc:WasteObligationsBaseAddress", ConfigBuilder.WasteObligationsBaseAddress },
                { "StartupUtcTimestampOverride", now }
            },
            new WebApiOptions { ServiceRole = ServiceRoleConstants.Approved, PrnSearchData = prnSearchData });
        await Context.Client.AuthenticateDefaultUser();

        var response = await Context.Client.GetAsync(SearchPath);
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        return await response.Content.ReadAsStringAsync();
    }
}
