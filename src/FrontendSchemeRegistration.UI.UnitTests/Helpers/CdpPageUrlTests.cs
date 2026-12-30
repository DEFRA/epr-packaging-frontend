namespace FrontendSchemeRegistration.UI.UnitTests.Helpers;

using System.Globalization;
using EPR.Common.Authorization.Models;
using FluentAssertions;
using FrontendSchemeRegistration.UI.Constants;
using UI.Helpers;
using UI.Sessions;
using Application.DTOs.ComplianceScheme;

[TestFixture]
public class CdpPageUrlTests
{
    private const string BaseAddress = "https://obligations.example/";
    private static readonly Guid OrganisationId = Guid.NewGuid();
    private CultureInfo _originalUiCulture = null!;

    private static Organisation Producer => new() { Id = OrganisationId, OrganisationRole = OrganisationRoles.Producer };
    private static Organisation ComplianceScheme => new() { Id = OrganisationId, OrganisationRole = OrganisationRoles.ComplianceScheme };

    [SetUp]
    public void SetUp() => _originalUiCulture = CultureInfo.CurrentUICulture;

    [TearDown]
    public void TearDown() => CultureInfo.CurrentUICulture = _originalUiCulture;

    [TestCase(CdpPage.Obligations, 2027, null, null, "/producer/{0}/obligations?year=2027")]
    [TestCase(CdpPage.Obligations, null, null, null, "/producer/{0}/obligations")]
    [TestCase(CdpPage.ObligationsPerMaterial, 2027, "plastic", null, "/producer/{0}/obligations/plastic?year=2027")]
    [TestCase(CdpPage.ChooseYear, null, null, null, "/producer/{0}/obligations/choose-year")]
    [TestCase(CdpPage.ComplianceRecord, null, null, null, "/producer/{0}/obligations/compliance-record?year=2025")]
    [TestCase(CdpPage.PrnList, null, null, null, "/producer/{0}/prns")]
    [TestCase(CdpPage.PrnList, 2027, null, null, "/producer/{0}/prns?year=2027")]
    [TestCase(CdpPage.Prn, null, null, "11111111-1111-1111-1111-111111111111", "/producer/{0}/prns/11111111-1111-1111-1111-111111111111")]
    [TestCase(CdpPage.PrnsCsv, 2027, null, null, "/producer/{0}/obligations/prns.csv?year=2027")]
    public void GetCdpPageUrl_ForDirectProducer_BuildsProducerPath(CdpPage page, int? year, string? material, string? id, string expectedPath)
    {
        var url = CsocHelper.GetCdpPageUrl(BaseAddress, Producer, null, page, year, material, id);

        var expectedUrl = BaseAddress.TrimEnd('/') + string.Format(expectedPath, OrganisationId);

        // Every link to Waste Obligations says the language, English included.
        url.Should().Be(expectedUrl + (expectedUrl.Contains('?') ? "&lang=en" : "?lang=en"));
    }

    [Test]
    public void GetCdpPageUrl_ForComplianceScheme_UsesSelectedSchemeId()
    {
        var schemeId = Guid.NewGuid();
        var registrationSession = new RegistrationSession
        {
            SelectedComplianceScheme = new ComplianceSchemeDto { Id = schemeId }
        };

        var url = CsocHelper.GetCdpPageUrl(BaseAddress, ComplianceScheme, registrationSession, CdpPage.Obligations, 2027, null, null);

        url.Should().Be($"https://obligations.example/cso/{schemeId}/obligations?year=2027&lang=en");
    }

    [Test]
    public void GetCdpPageUrl_ForWelshUser_AddsLangQuery()
    {
        CultureInfo.CurrentUICulture = new CultureInfo("cy");

        var url = CsocHelper.GetCdpPageUrl(BaseAddress, Producer, null, CdpPage.Obligations, 2027, null, null);

        url.Should().Be($"https://obligations.example/producer/{OrganisationId}/obligations?year=2027&lang=cy");
    }

    [TestCase("en")]
    [TestCase("en-GB")]
    [TestCase("fr")]
    public void GetCdpPageUrl_SendsEnglish_WhenTheLanguageIsNotWelsh(string culture)
    {
        CultureInfo.CurrentUICulture = new CultureInfo(culture);

        var url = CsocHelper.GetCdpPageUrl(BaseAddress, Producer, null, CdpPage.Obligations, 2027, null, null);

        url.Should().Be($"https://obligations.example/producer/{OrganisationId}/obligations?year=2027&lang=en");
    }

    [Test]
    public void GetChooseObligationYearUrl_SendsTheLanguage_InEnglishAndWelsh()
    {
        CultureInfo.CurrentUICulture = new CultureInfo("en-GB");
        CsocHelper.GetChooseObligationYearUrl(BaseAddress, Producer, null)
            .Should().Be($"https://obligations.example/producer/{OrganisationId}/obligations/choose-year?lang=en");

        CultureInfo.CurrentUICulture = new CultureInfo("cy-GB");
        CsocHelper.GetChooseObligationYearUrl(BaseAddress, Producer, null)
            .Should().Be($"https://obligations.example/producer/{OrganisationId}/obligations/choose-year?lang=cy");
    }

    [TestCase(null)]
    [TestCase("")]
    public void GetCdpPageUrl_WithoutBaseAddress_ReturnsNull(string? baseAddress)
    {
        CsocHelper.GetCdpPageUrl(baseAddress, Producer, null, CdpPage.Obligations, null, null, null).Should().BeNull();
    }

    [Test]
    public void GetCdpPageUrl_ForOrganisationThatIsNeitherProducerNorScheme_ReturnsNull()
    {
        var url = CsocHelper.GetCdpPageUrl(BaseAddress, new Organisation { Id = OrganisationId }, null, CdpPage.Obligations, null, null, null);

        url.Should().BeNull();
    }
}
