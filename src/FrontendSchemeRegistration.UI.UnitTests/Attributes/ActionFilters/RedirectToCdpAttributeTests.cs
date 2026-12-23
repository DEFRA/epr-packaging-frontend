namespace FrontendSchemeRegistration.UI.UnitTests.Attributes.ActionFilters;

using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using EPR.Common.Authorization.Models;
using EPR.Common.Authorization.Sessions;
using FluentAssertions;
using FrontendSchemeRegistration.Application.Constants;
using FrontendSchemeRegistration.Application.DTOs.ComplianceScheme;
using FrontendSchemeRegistration.Application.Services.Interfaces;
using FrontendSchemeRegistration.Application.Options;
using FrontendSchemeRegistration.UI.Constants;
using FrontendSchemeRegistration.UI.Helpers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Microsoft.FeatureManagement;
using Moq;
using UI.Attributes.ActionFilters;
using UI.Sessions;

[TestFixture]
public class RedirectToCdpAttributeTests
{
    private const string BaseAddress = "https://obligations.example";
    private static readonly Guid OrganisationId = Guid.NewGuid();
    private Mock<ActionExecutionDelegate> _next = null!;
    private Mock<ISessionManager<FrontendSchemeRegistrationSession>> _sessionManager = null!;
    private FrontendSchemeRegistrationSession _session = null!;
    private Organisation _organisation = null!;
    private Mock<IComplianceSchemeService> _complianceSchemeService = null!;
    private Mock<IFeatureManager> _featureManager = null!;
    private CultureInfo _originalUiCulture = null!;

    [SetUp]
    public void SetUp()
    {
        _originalUiCulture = CultureInfo.CurrentUICulture;
        _next = new Mock<ActionExecutionDelegate>();
        _featureManager = new Mock<IFeatureManager>();
        _featureManager.Setup(x => x.IsEnabledAsync(FeatureFlags.ShowPrnsOnCdp)).ReturnsAsync(true);
        _featureManager.Setup(x => x.IsEnabledAsync(FeatureFlags.ShowPrn)).ReturnsAsync(true);
        _featureManager.Setup(x => x.IsEnabledAsync(FeatureFlags.ShowMultiYearObligations)).ReturnsAsync(true);
        _complianceSchemeService = new Mock<IComplianceSchemeService>();
        _sessionManager = new Mock<ISessionManager<FrontendSchemeRegistrationSession>>();
        _session = new FrontendSchemeRegistrationSession();
        _organisation = new Organisation { Id = OrganisationId, OrganisationRole = OrganisationRoles.Producer };
        _sessionManager.Setup(x => x.GetSessionAsync(It.IsAny<ISession>())).ReturnsAsync(_session);
    }

    [TearDown]
    public void TearDown() => CultureInfo.CurrentUICulture = _originalUiCulture;

    // Every link to Waste Obligations says the language, English included.
    private static string InEnglish(string url) => url + (url.Contains('?') ? "&lang=en" : "?lang=en");

    // The same address inside an HTML attribute, where the ampersand is escaped.
    private static string InEnglishInHtml(string url) => url + (url.Contains('?') ? "&amp;lang=en" : "?lang=en");

    [Test]
    public async Task ForwardsToTheCdpNote_WithoutARedirect_AfterASingleAccept()
    {
        var context = CreateContext("?afterSubmit=True", id: "11111111-1111-1111-1111-111111111111");

        await CreateFilter(CdpPage.Prn).OnActionExecutionAsync(context, _next.Object);

        var url = InEnglish($"{BaseAddress}/producer/{OrganisationId}/prns/11111111-1111-1111-1111-111111111111");
        context.Result.Should().BeOfType<ContentResult>().Which.Content
            .Should().Contain($"<meta http-equiv=\"refresh\" content=\"0;url={url}\">");
        _next.Verify(next => next(), Times.Never);
    }

    [TestCase(CdpPage.PrnList, "?afterSubmit=True", "/prns")]
    [TestCase(CdpPage.ComplianceRecord, "?afterSubmit=True", "/obligations/compliance-record?year=2025")]
    [TestCase(CdpPage.Obligations, "?year=2027&afterSubmit=True", "/obligations?year=2027")]
    public async Task ForwardsToCdp_WithoutARedirect_AfterAFormIsSent(CdpPage page, string query, string expectedPath)
    {
        var context = CreateContext(query);

        await CreateFilter(page).OnActionExecutionAsync(context, _next.Object);

        context.Result.Should().BeOfType<ContentResult>().Which.Content
            .Should().Contain($"content=\"0;url={InEnglishInHtml($"{BaseAddress}/producer/{OrganisationId}{expectedPath}")}\">");
    }

    [Test]
    public async Task CallsNext_AfterABulkAccept_SoTheAzurePageConfirmsIt()
    {
        _session.PrnSession.SelectedPrnIds = [Guid.NewGuid()];
        var context = CreateContext("?afterBulkAccept=True", action: "AcceptedPrns");

        await CreateFilter(CdpPage.PrnList).OnActionExecutionAsync(context, _next.Object);

        context.Result.Should().BeNull();
        _next.Verify(next => next(), Times.Once);
    }

    [TestCase("SelectMultiplePrns", true, Description = "an address other than the confirmation")]
    [TestCase("AcceptedPrns", false, Description = "no notes to confirm")]
    public async Task Redirects_WithTheBulkAcceptMarker_WhenThereIsNothingToConfirm(string action, bool hasNotes)
    {
        _session.PrnSession.SelectedPrnIds = hasNotes ? [Guid.NewGuid()] : [];
        var context = CreateContext("?afterBulkAccept=True", action: action);

        await CreateFilter(CdpPage.PrnList).OnActionExecutionAsync(context, _next.Object);

        context.Result.Should().BeOfType<RedirectResult>().Which.Url
            .Should().Be(InEnglish($"{BaseAddress}/producer/{OrganisationId}/prns"));
        _next.Verify(next => next(), Times.Never);
    }

    [Test]
    public void Attribute_RunsBeforeTheActionFiltersThatChangeSession()
    {
        var attribute = new RedirectToCdpAttribute(CdpPage.Obligations);

        attribute.ImplementationType.Should().Be<RedirectToCdpFilter>();
        attribute.Order.Should().BeLessThan(new RequestedObligationYearAttribute().Order);
    }

    [TestCase(CdpPage.Obligations, "?year=2027", null, null, "/obligations?year=2027")]
    [TestCase(CdpPage.Obligations, "?year=2026", null, null, "/obligations?year=2026")]
    [TestCase(CdpPage.Obligations, "?year=2025", null, null, "/obligations/compliance-record?year=2025")]
    [TestCase(CdpPage.Obligations, "?year=2024", null, null, "/obligations/compliance-record?year=2025")]
    [TestCase(CdpPage.ObligationsPerMaterial, "?year=2025", "plastic", null, "/obligations/compliance-record?year=2025")]
    [TestCase(CdpPage.Obligations, "?year=2026&year=2027", null, null, "/obligations?year=2027")]
    [TestCase(CdpPage.Obligations, "?year=2026&year=2025", null, null, "/obligations/compliance-record?year=2025")]
    [TestCase(CdpPage.Prn, "?year=2027", null, "11111111-1111-1111-1111-111111111111", "/prns/11111111-1111-1111-1111-111111111111?year=2027")]
    [TestCase(CdpPage.Prn, "?year=2026", null, "11111111-1111-1111-1111-111111111111", "/prns/11111111-1111-1111-1111-111111111111?year=2026")]
    [TestCase(CdpPage.Prn, "?year=2025", null, "11111111-1111-1111-1111-111111111111", "/obligations/compliance-record?year=2025")]
    [TestCase(CdpPage.Prn, "?year=2022", null, "11111111-1111-1111-1111-111111111111", "/obligations/compliance-record?year=2025")]
    [TestCase(CdpPage.PrnList, "?year=2026", null, null, "/prns?year=2026")]
    [TestCase(CdpPage.PrnList, "?year=2025", null, null, "/obligations/compliance-record?year=2025")]
    [TestCase(CdpPage.PrnList, "?year=2022", null, null, "/obligations/compliance-record?year=2025")]
    [TestCase(CdpPage.ChooseYear, "?year=2027&page=3", null, null, "/obligations/choose-year")]
    [TestCase(CdpPage.Obligations, "?year=2028", null, null, "/obligations?year=2026")]
    [TestCase(CdpPage.ObligationsPerMaterial, "?year=2030", "plastic", null, "/obligations/plastic?year=2026")]
    [TestCase(CdpPage.PrnList, "?year=2028", null, null, "/prns?year=2026")]
    [TestCase(CdpPage.Prn, "?year=2028", null, "11111111-1111-1111-1111-111111111111", "/prns/11111111-1111-1111-1111-111111111111?year=2026")]
    [TestCase(CdpPage.PrnsCsv, "?year=2028", null, null, "/obligations/prns.csv?year=2026")]
    [TestCase(CdpPage.ObligationsPerMaterial, "?year=2027", "plastic", null, "/obligations/plastic?year=2027")]
    [TestCase(CdpPage.ComplianceRecord, "", null, null, "/obligations/compliance-record?year=2025")]
    [TestCase(CdpPage.PrnList, "?search=abc&sortBy=tonnage-asc&filterBy=awaiting-wood&page=3", null, null, "/prns")]
    [TestCase(CdpPage.Obligations, "?search=abc&sortBy=tonnage-asc&page=2", null, null, "/obligations?year=2026")]
    [TestCase(CdpPage.PrnsCsv, "?year=2027", null, null, "/obligations/prns.csv?year=2027")]
    [TestCase(CdpPage.PrnsCsv, "?year=2025", null, null, "/obligations/compliance-record?year=2025")]
    [TestCase(CdpPage.PrnsCsv, "?year=2022", null, null, "/obligations/compliance-record?year=2025")]
    [TestCase(CdpPage.PrnsCsv, "", null, null, "/obligations/choose-year")]
    [TestCase(CdpPage.PrnsCsv, "?year=abc", null, null, "/obligations/choose-year")]
    [TestCase(CdpPage.Prn, "", null, "11111111-1111-1111-1111-111111111111", "/prns/11111111-1111-1111-1111-111111111111")]
    public async Task Redirects_ToTheMatchingCdpPage_AndDropsQueryParametersCdpDoesNotRead(
        CdpPage page, string query, string? material, string? id, string expectedPath)
    {
        var context = CreateContext(query, material, id);

        await CreateFilter(page).OnActionExecutionAsync(context, _next.Object);

        var redirect = context.Result.Should().BeOfType<RedirectResult>().Subject;
        redirect.Url.Should().Be(InEnglish($"{BaseAddress}/producer/{OrganisationId}{expectedPath}"));
        redirect.Permanent.Should().BeFalse();
        _next.Verify(next => next(), Times.Never);
    }

    [Test]
    public async Task Redirects_ToTheSchemePath_ForAComplianceSchemeAdministrator()
    {
        var schemeId = Guid.NewGuid();
        _organisation.OrganisationRole = OrganisationRoles.ComplianceScheme;
        _session.RegistrationSession.SelectedComplianceScheme = new() { Id = schemeId };
        var context = CreateContext("?year=2027");

        await CreateFilter(CdpPage.Obligations).OnActionExecutionAsync(context, _next.Object);

        context.Result.Should().BeOfType<RedirectResult>().Which.Url
            .Should().Be(InEnglish($"{BaseAddress}/cso/{schemeId}/obligations?year=2027"));
    }

    [Test]
    public async Task Redirects_InWelsh_WhenTheUserChoseCymraeg()
    {
        CultureInfo.CurrentUICulture = new CultureInfo("cy");
        var context = CreateContext("?year=2027");

        await CreateFilter(CdpPage.Obligations).OnActionExecutionAsync(context, _next.Object);

        context.Result.Should().BeOfType<RedirectResult>().Which.Url
            .Should().Be($"{BaseAddress}/producer/{OrganisationId}/obligations?year=2027&lang=cy");
    }

    [TestCase("")]
    [TestCase("?year=abc")]
    [TestCase("?year=1999999999999")]
    [TestCase("?year=2101")]
    public async Task Redirects_WithTheCurrentComplianceYear_WhenThereIsNoUsableYear(string query)
    {
        var context = CreateContext(query);

        await CreateFilter(CdpPage.Obligations).OnActionExecutionAsync(context, _next.Object);

        context.Result.Should().BeOfType<RedirectResult>().Which.Url
            .Should().Be(InEnglish($"{BaseAddress}/producer/{OrganisationId}/obligations?year=2026"));
    }

    [TestCase(CdpPage.PrnList, "/prns")]
    [TestCase(CdpPage.Prn, "/prns/11111111-1111-1111-1111-111111111111")]
    public async Task Redirects_WithoutAPastYear_OnAPrnPage_WhenMultiYearObligationsAreOff(CdpPage page, string expectedPath)
    {
        _featureManager.Setup(x => x.IsEnabledAsync(FeatureFlags.ShowMultiYearObligations)).ReturnsAsync(false);
        var context = CreateContext("?year=2025", null, "11111111-1111-1111-1111-111111111111");

        await CreateFilter(page).OnActionExecutionAsync(context, _next.Object);

        context.Result.Should().BeOfType<RedirectResult>().Which.Url
            .Should().Be(InEnglish($"{BaseAddress}/producer/{OrganisationId}{expectedPath}"));
    }

    [TestCase("", "/obligations/prns.csv?year=2026")]
    [TestCase("?year=2025", "/obligations/prns.csv?year=2026")]
    [TestCase("?year=2027", "/obligations/prns.csv?year=2027")]
    public async Task Redirects_WithAYear_OnTheCsvLink_WhenMultiYearObligationsAreOff(string query, string expectedPath)
    {
        _featureManager.Setup(x => x.IsEnabledAsync(FeatureFlags.ShowMultiYearObligations)).ReturnsAsync(false);
        var context = CreateContext(query);

        await CreateFilter(CdpPage.PrnsCsv).OnActionExecutionAsync(context, _next.Object);

        context.Result.Should().BeOfType<RedirectResult>().Which.Url
            .Should().Be(InEnglish($"{BaseAddress}/producer/{OrganisationId}{expectedPath}"));
    }

    [TestCase("en", "Continue", "?lang=en")]
    [TestCase("cy", "Parhau", "?lang=cy")]
    public async Task ForwardingPage_HasTheLanguageATitleAndALinkInThatLanguage(string language, string text, string query)
    {
        CultureInfo.CurrentUICulture = new CultureInfo(language);
        var localizer = new Mock<IStringLocalizer<SharedResources>>();
        localizer.Setup(x => x["continue"]).Returns(new LocalizedString("continue", text));
        var context = CreateContext("?afterSubmit=True");
        context.HttpContext.RequestServices = new ServiceCollection()
            .AddSingleton(localizer.Object)
            .BuildServiceProvider();

        await CreateFilter(CdpPage.PrnList).OnActionExecutionAsync(context, _next.Object);

        var url = $"{BaseAddress}/producer/{OrganisationId}/prns{query}";
        context.Result.Should().BeOfType<ContentResult>().Which.Content.Should()
            .Contain($"<html lang=\"{language}\">")
            .And.Contain($"<title>{text}</title>")
            .And.Contain($"content=\"0;url={url}\">")
            .And.Contain($"<a href=\"{url}\">{text}</a>");
    }

    [Test]
    public async Task ForwardingPage_FallsBackToEnglishText_WhenThereIsNoLocalizer()
    {
        var context = CreateContext("?afterSubmit=True");

        await CreateFilter(CdpPage.PrnList).OnActionExecutionAsync(context, _next.Object);

        context.Result.Should().BeOfType<ContentResult>().Which.Content.Should().Contain("<title>Continue</title>");
    }

    [TestCase("POST")]
    [TestCase("PUT")]
    public async Task CallsNext_WhenTheRequestIsNotAPageLoad(string method)
    {
        var context = CreateContext("?year=2027");
        context.HttpContext.Request.Method = method;

        await CreateFilter(CdpPage.PrnList).OnActionExecutionAsync(context, _next.Object);

        context.Result.Should().BeNull();
        _next.Verify(next => next(), Times.Once);
    }

    [Test]
    public async Task Redirects_AProducer_WhenThereIsNoSessionYet()
    {
        _sessionManager.Setup(x => x.GetSessionAsync(It.IsAny<ISession>())).ReturnsAsync((FrontendSchemeRegistrationSession?)null);
        var context = CreateContext();

        await CreateFilter(CdpPage.Obligations).OnActionExecutionAsync(context, _next.Object);

        context.Result.Should().BeOfType<RedirectResult>().Which.Url
            .Should().Be(InEnglish($"{BaseAddress}/producer/{OrganisationId}/obligations?year=2026"));
    }

    [Test]
    public async Task Redirects_ToTheOnlyScheme_WhenAComplianceSchemeUserHasNotChosenOne()
    {
        var schemeId = Guid.NewGuid();
        _organisation.OrganisationRole = OrganisationRoles.ComplianceScheme;
        _complianceSchemeService.Setup(x => x.GetOperatorComplianceSchemes(OrganisationId))
            .ReturnsAsync([new ComplianceSchemeDto { Id = schemeId }]);
        var context = CreateContext("?year=2027");

        await CreateFilter(CdpPage.Obligations).OnActionExecutionAsync(context, _next.Object);

        context.Result.Should().BeOfType<RedirectResult>().Which.Url
            .Should().Be(InEnglish($"{BaseAddress}/cso/{schemeId}/obligations?year=2027"));
        _session.RegistrationSession.SelectedComplianceScheme.Should().BeNull();
    }

    [Test]
    public async Task Redirects_ToAccountHome_WhenAComplianceSchemeUserHasSeveralSchemesAndHasNotChosenOne()
    {
        _organisation.OrganisationRole = OrganisationRoles.ComplianceScheme;
        _complianceSchemeService.Setup(x => x.GetOperatorComplianceSchemes(OrganisationId))
            .ReturnsAsync([new ComplianceSchemeDto { Id = Guid.NewGuid() }, new ComplianceSchemeDto { Id = Guid.NewGuid() }]);
        var context = CreateContext("?year=2027");

        await CreateFilter(CdpPage.Obligations).OnActionExecutionAsync(context, _next.Object);

        var redirect = context.Result.Should().BeOfType<RedirectToActionResult>().Subject;
        redirect.ControllerName.Should().Be("ComplianceSchemeLanding");
        redirect.ActionName.Should().Be("Get");
        _next.Verify(next => next(), Times.Never);
    }

    [Test]
    public async Task CallsNext_WhenTheRedirectIsSwitchedOff()
    {
        _featureManager.Setup(x => x.IsEnabledAsync(FeatureFlags.ShowPrnsOnCdp)).ReturnsAsync(false);
        var context = CreateContext("?year=2027");

        await CreateFilter(CdpPage.Obligations).OnActionExecutionAsync(context, _next.Object);

        context.Result.Should().BeNull();
        _next.Verify(next => next(), Times.Once);
    }

    [Test]
    public async Task CallsNext_WhenAComplianceSchemeOperatorHasNoSchemes()
    {
        _organisation.OrganisationRole = OrganisationRoles.ComplianceScheme;
        _complianceSchemeService.Setup(x => x.GetOperatorComplianceSchemes(OrganisationId)).ReturnsAsync([]);
        var context = CreateContext();

        await CreateFilter(CdpPage.Obligations).OnActionExecutionAsync(context, _next.Object);

        context.Result.Should().BeNull();
        _next.Verify(next => next(), Times.Once);
    }

    [Test]
    public async Task CallsNext_WhenTheUserHasNoUserData()
    {
        var context = CreateContext();
        context.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity());

        await CreateFilter(CdpPage.Obligations).OnActionExecutionAsync(context, _next.Object);

        context.Result.Should().BeNull();
        _next.Verify(next => next(), Times.Once);
    }

    [Test]
    public async Task CallsNext_WhenNoCdpUrlCanBeBuilt()
    {
        _organisation.OrganisationRole = null;
        var context = CreateContext();

        await CreateFilter(CdpPage.Obligations).OnActionExecutionAsync(context, _next.Object);

        context.Result.Should().BeNull();
        _next.Verify(next => next(), Times.Once);
    }

    [Test]
    public async Task CallsNext_WhenTheSchemeLookupFails()
    {
        _organisation.OrganisationRole = OrganisationRoles.ComplianceScheme;
        _complianceSchemeService.Setup(x => x.GetOperatorComplianceSchemes(OrganisationId))
            .ThrowsAsync(new HttpRequestException("Service unavailable"));
        var context = CreateContext("?year=2027");

        await CreateFilter(CdpPage.Obligations).OnActionExecutionAsync(context, _next.Object);

        context.Result.Should().BeNull();
        _next.Verify(next => next(), Times.Once);
    }

    [TestCase(CdpPage.Obligations, FeatureFlags.ShowPrn)]
    [TestCase(CdpPage.PrnList, FeatureFlags.ShowPrn)]
    [TestCase(CdpPage.ChooseYear, FeatureFlags.ShowMultiYearObligations)]
    [TestCase(CdpPage.ComplianceRecord, FeatureFlags.ShowMultiYearObligations)]
    public async Task CallsNext_WhenThePageIsSwitchedOff(CdpPage page, string featureFlag)
    {
        _featureManager.Setup(x => x.IsEnabledAsync(featureFlag)).ReturnsAsync(false);
        var context = CreateContext();

        await CreateFilter(page).OnActionExecutionAsync(context, _next.Object);

        context.Result.Should().BeNull();
        _next.Verify(next => next(), Times.Once);
    }

    [TestCase(CdpPage.Obligations, "", 2027, "/obligations?year=2027")]
    [TestCase(CdpPage.ObligationsPerMaterial, "", 2027, "/obligations/plastic?year=2027")]
    [TestCase(CdpPage.Obligations, "", 2025, "/obligations/compliance-record?year=2025")]
    [TestCase(CdpPage.Obligations, "?year=2026", 2027, "/obligations?year=2026")]
    [TestCase(CdpPage.PrnsCsv, "", 2027, "/obligations/choose-year")]
    public async Task Redirects_WithTheYearSavedInTheSession_OnAnObligationsPageWithNoYear(
        CdpPage page, string query, int savedYear, string expectedPath)
    {
        _session.PrnSession.SelectedObligationYear = savedYear;
        var context = CreateContext(query, "plastic");

        await CreateFilter(page).OnActionExecutionAsync(context, _next.Object);

        context.Result.Should().BeOfType<RedirectResult>().Which.Url
            .Should().Be(InEnglish($"{BaseAddress}/producer/{OrganisationId}{expectedPath}"));
    }

    [Test]
    public async Task Redirects_WithTheCurrentYearNotTheSavedOne_WhenMultiYearObligationsAreOff()
    {
        _featureManager.Setup(x => x.IsEnabledAsync(FeatureFlags.ShowMultiYearObligations)).ReturnsAsync(false);
        _session.PrnSession.SelectedObligationYear = 2027;
        var context = CreateContext();

        await CreateFilter(CdpPage.Obligations).OnActionExecutionAsync(context, _next.Object);

        context.Result.Should().BeOfType<RedirectResult>().Which.Url
            .Should().Be(InEnglish($"{BaseAddress}/producer/{OrganisationId}/obligations?year=2026"));
    }

    [TestCase("Aluminium", "aluminium")]
    [TestCase("Glass", "glass")]
    [TestCase("GlassRemelt", "glass")]
    [TestCase("RemainingGlass", "glass")]
    [TestCase("Paper", "paper")]
    [TestCase("Plastic", "plastic")]
    [TestCase("Steel", "steel")]
    [TestCase("Wood", "wood")]
    [TestCase("PLASTIC", "plastic")]
    public async Task Redirects_ToTheCdpNameForTheMaterial(string azureMaterial, string cdpMaterial)
    {
        var context = CreateContext("?year=2027", azureMaterial);

        await CreateFilter(CdpPage.ObligationsPerMaterial).OnActionExecutionAsync(context, _next.Object);

        context.Result.Should().BeOfType<RedirectResult>().Which.Url
            .Should().Be(InEnglish($"{BaseAddress}/producer/{OrganisationId}/obligations/{cdpMaterial}?year=2027"));
    }

    [TestCase("Totals")]
    [TestCase("nonsense")]
    public async Task Redirects_ToAllMaterials_WhenCdpHasNoPageForTheMaterial(string material)
    {
        var context = CreateContext("?year=2027", material);

        await CreateFilter(CdpPage.ObligationsPerMaterial).OnActionExecutionAsync(context, _next.Object);

        context.Result.Should().BeOfType<RedirectResult>().Which.Url
            .Should().Be(InEnglish($"{BaseAddress}/producer/{OrganisationId}/obligations?year=2027"));
    }

    [TestCase(CdpPage.Obligations, "?year=2025", "/obligations?year=2026")]
    [TestCase(CdpPage.ObligationsPerMaterial, "?year=2024", "/obligations/plastic?year=2026")]
    [TestCase(CdpPage.Obligations, "?year=2027", "/obligations?year=2027")]
    public async Task Redirects_IgnoringAPastYear_WhenMultiYearObligationsAreOff(
        CdpPage page, string query, string expectedPath)
    {
        _featureManager.Setup(x => x.IsEnabledAsync(FeatureFlags.ShowMultiYearObligations)).ReturnsAsync(false);
        var context = CreateContext(query, "plastic");

        await CreateFilter(page).OnActionExecutionAsync(context, _next.Object);

        context.Result.Should().BeOfType<RedirectResult>().Which.Url
            .Should().Be(InEnglish($"{BaseAddress}/producer/{OrganisationId}{expectedPath}"));
    }

    private RedirectToCdpFilter CreateFilter(CdpPage page) => new(
        page,
        _sessionManager.Object,
        _complianceSchemeService.Object,
        _featureManager.Object,
        Options.Create(new CsocOptions { WasteObligationsBaseAddress = BaseAddress }),
        // January still belongs to the compliance year before.
        new FakeTimeProvider(new DateTimeOffset(2027, 1, 15, 12, 0, 0, TimeSpan.Zero)),
        NullLogger<RedirectToCdpFilter>.Instance);

    private ActionExecutingContext CreateContext(string query = "", string? material = null, string? id = null, string action = "")
    {
        var httpContext = new DefaultHttpContext { Session = Mock.Of<ISession>() };
        httpContext.Request.Method = HttpMethods.Get;
        httpContext.User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.UserData, JsonSerializer.Serialize(new UserData { Organisations = [_organisation] }))]));
        httpContext.Request.QueryString = new QueryString(query);

        var routeData = new RouteData();
        if (material is not null) routeData.Values["material"] = material;
        if (id is not null) routeData.Values["id"] = id;

        return new ActionExecutingContext(
            new ActionContext(httpContext, routeData, new ControllerActionDescriptor { ActionName = action }, Mock.Of<ModelStateDictionary>()),
            new List<IFilterMetadata>(),
            new Dictionary<string, object?>(),
            Mock.Of<Controller>());
    }
}
