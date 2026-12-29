namespace FrontendSchemeRegistration.UI.UnitTests.Helpers;

using Constants;
using EPR.Common.Authorization.Models;
using FluentAssertions;
using System;
using Application.DTOs.ComplianceScheme;
using UI.Helpers;
using UI.Sessions;

[TestFixture]
public class CsocHelperTests
{
    [TestCase(null, null)]
    [TestCase("", null)]
    [TestCase("https://waste-obligations.example", "https://waste-obligations.example/clear-session")]
    [TestCase("https://waste-obligations.example/", "https://waste-obligations.example/clear-session")]
    public void GetWasteObligationsClearSessionUrl_ReturnsExpectedUrl(
        string? baseAddress,
        string? expectedUrl)
    {
        CsocHelper.GetWasteObligationsClearSessionUrl(baseAddress).Should().Be(expectedUrl);
    }

    [Test]
    public void ResolveSignOutCallbackUrl_ReturnsObligationsClearSessionUrl()
    {
        CsocHelper.ResolveSignOutCallbackUrl(
                "/signed-out",
                "https://waste-obligations.example")
            .Should().Be("https://waste-obligations.example/clear-session");
    }

    [Test]
    public void ResolveSignOutCallbackUrl_WhenObligationsNotConfigured_ReturnsSignedOutUrl()
    {
        CsocHelper.ResolveSignOutCallbackUrl(
                "/signed-out",
                wasteObligationsBaseAddress: null)
            .Should().Be("/signed-out");
    }

    [Test]
    public void GetChooseObligationYearUrl_WhenBaseAddressMissing_ShouldBeNull()
    {
        var result = CsocHelper.GetChooseObligationYearUrl(
            " ",
            new Organisation
            {
                Id = Guid.NewGuid(),
                OrganisationRole = OrganisationRoles.Producer
            },
            null);

        result.Should().BeNull();
    }

    [Test]
    public void GetChooseObligationYearUrl_WhenOrganisationIdMissing_ShouldBeNull()
    {
        var result = CsocHelper.GetChooseObligationYearUrl(
            "https://understanding-obligations",
            new Organisation { OrganisationRole = OrganisationRoles.Producer },
            null);

        result.Should().BeNull();
    }

    [Test]
    public void GetChooseObligationYearUrl_WhenNeitherProducerNorComplianceScheme_ShouldBeNull()
    {
        var result = CsocHelper.GetChooseObligationYearUrl(
            "https://understanding-obligations",
            new Organisation
            {
                Id = Guid.NewGuid(),
                OrganisationRole = "Regulator"
            },
            null);

        result.Should().BeNull();
    }

    [Test]
    public void GetChooseObligationYearUrl_WhenDirectProducer_ShouldBuildProducerChooseYearUrl()
    {
        var organisationId = Guid.NewGuid();

        var result = CsocHelper.GetChooseObligationYearUrl(
            "https://understanding-obligations/",
            new Organisation
            {
                Id = organisationId,
                OrganisationRole = OrganisationRoles.Producer
            },
            null);

        result.Should().Be($"https://understanding-obligations/producer/{organisationId}/obligations/choose-year?lang=en");
    }

    [Test]
    public void GetChooseObligationYearUrl_WhenComplianceScheme_ShouldUseSelectedComplianceScheme()
    {
        var complianceSchemeId = Guid.NewGuid();

        var result = CsocHelper.GetChooseObligationYearUrl(
            "https://understanding-obligations",
            new Organisation
            {
                Id = Guid.NewGuid(),
                OrganisationRole = OrganisationRoles.ComplianceScheme
            },
            new RegistrationSession
            {
                SelectedComplianceScheme = new ComplianceSchemeDto { Id = complianceSchemeId }
            });

        result.Should().Be($"https://understanding-obligations/cso/{complianceSchemeId}/obligations/choose-year?lang=en");
    }

    [Test]
    public void GetChooseObligationYearUrl_WhenComplianceSchemeNotSelected_ShouldUseOrganisationId()
    {
        var organisationId = Guid.NewGuid();

        var result = CsocHelper.GetChooseObligationYearUrl(
            "https://understanding-obligations",
            new Organisation
            {
                Id = organisationId,
                OrganisationRole = OrganisationRoles.ComplianceScheme
            },
            new RegistrationSession());

        result.Should().Be($"https://understanding-obligations/cso/{organisationId}/obligations/choose-year?lang=en");
    }

    [Test]
    [SetUICulture(Language.Welsh)]
    public void GetChooseObligationYearUrl_WhenWelsh_ShouldAppendLang()
    {
        var organisationId = Guid.NewGuid();

        var result = CsocHelper.GetChooseObligationYearUrl(
            "https://understanding-obligations",
            new Organisation
            {
                Id = organisationId,
                OrganisationRole = OrganisationRoles.Producer
            },
            null);

        result.Should().Be($"https://understanding-obligations/producer/{organisationId}/obligations/choose-year?lang=cy");
    }

    [Test]
    public void GetPrnUrl_WhenDirectProducer_ShouldBuildProducerPrnUrlForTheYear()
    {
        var organisationId = Guid.NewGuid();
        var prnId = Guid.NewGuid();

        var result = CsocHelper.GetPrnUrl(
            "https://understanding-obligations/",
            new Organisation
            {
                Id = organisationId,
                OrganisationRole = OrganisationRoles.Producer
            },
            null,
            prnId,
            2026);

        result.Should().Be($"https://understanding-obligations/producer/{organisationId}/prns/{prnId}?year=2026&lang=en");
    }

    [Test]
    public void GetPrnUrl_WhenComplianceScheme_ShouldUseSelectedComplianceScheme()
    {
        var complianceSchemeId = Guid.NewGuid();
        var prnId = Guid.NewGuid();

        var result = CsocHelper.GetPrnUrl(
            "https://understanding-obligations",
            new Organisation
            {
                Id = Guid.NewGuid(),
                OrganisationRole = OrganisationRoles.ComplianceScheme
            },
            new RegistrationSession
            {
                SelectedComplianceScheme = new ComplianceSchemeDto { Id = complianceSchemeId }
            },
            prnId,
            2025);

        result.Should().Be($"https://understanding-obligations/cso/{complianceSchemeId}/prns/{prnId}?year=2025&lang=en");
    }

    [Test]
    [SetUICulture(Language.Welsh)]
    public void GetPrnUrl_FromTheSearch_ShouldSaySoBeforeTheLanguage()
    {
        var organisationId = Guid.NewGuid();
        var prnId = Guid.NewGuid();

        var result = CsocHelper.GetPrnUrl(
            "https://understanding-obligations",
            new Organisation
            {
                Id = organisationId,
                OrganisationRole = OrganisationRoles.Producer
            },
            null,
            prnId,
            2026,
            fromSearch: true);

        result.Should().Be($"https://understanding-obligations/producer/{organisationId}/prns/{prnId}?year=2026&from=search&lang=cy");
    }

    [Test]
    public void GetPrnUrl_WhenBaseAddressMissing_ShouldBeNull()
    {
        var result = CsocHelper.GetPrnUrl(
            "",
            new Organisation
            {
                Id = Guid.NewGuid(),
                OrganisationRole = OrganisationRoles.Producer
            },
            null,
            Guid.NewGuid(),
            2026);

        result.Should().BeNull();
    }

    [Test]
    [SetUICulture(Language.Welsh)]
    public void GetPrnUrl_WhenWelsh_ShouldAppendLang()
    {
        var organisationId = Guid.NewGuid();
        var prnId = Guid.NewGuid();

        var result = CsocHelper.GetPrnUrl(
            "https://understanding-obligations",
            new Organisation
            {
                Id = organisationId,
                OrganisationRole = OrganisationRoles.Producer
            },
            null,
            prnId,
            2026);

        result.Should().Be($"https://understanding-obligations/producer/{organisationId}/prns/{prnId}?year=2026&lang=cy");
    }
}
