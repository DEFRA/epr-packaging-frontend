namespace FrontendSchemeRegistration.UI.UnitTests.Helpers;

using Application.Enums;
using Application.Extensions;
using Application.Options;
using Application.Services.Interfaces;
using Constants;
using EPR.Common.Authorization.Models;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.FeatureManagement;
using Moq;
using System;
using Application.DTOs.ComplianceScheme;
using Application.DTOs.Prns;
using UI.Helpers;
using UI.Sessions;
using UI.ViewModels.Prns;

[TestFixture]
public class CsocHelperTests
{
    private Mock<IFeatureManager> MockFeatureManager { get; set; } = null!;

    [SetUp]
    public void SetUp()
    {
        MockFeatureManager = new Mock<IFeatureManager>();
        MockFeatureManager.Setup(x => x.IsEnabledAsync(FeatureFlags.CsocEnabled)).ReturnsAsync(true);
    }

    [Test]
    public async Task CreateViewModel_WhenDisabled_ShouldBeNull()
    {
        MockFeatureManager.Setup(x => x.IsEnabledAsync(FeatureFlags.CsocEnabled)).ReturnsAsync(false);

        var result = await CsocHelper.CreateViewModel(
            MockFeatureManager.Object,
            isApprovedUser: false,
            new Organisation(),
            DateTime.Now,
            new CsocOptions());

        result.Should().BeNull();
    }

    [Test]
    public async Task CreateViewModel_WhenEnabled_AsDirectProducer_ShouldBuildViewModelAndCertificateUrl()
    {
        var now = DateTime.Now;
        var organisationId = Guid.NewGuid();

        var result = await CsocHelper.CreateViewModel(
            MockFeatureManager.Object,
            isApprovedUser: true,
            new Organisation
            {
                Id = organisationId,
                OrganisationRole = OrganisationRoles.Producer
            },
            now,
            new CsocOptions
            {
                WasteObligationsBaseAddress = "https://understanding-obligations"
            });

        result.Should().NotBeNull();
        result?.IsApprovedUser.Should().BeTrue();
        result?.IsComplianceScheme.Should().BeFalse();
        result?.IsDirectProducer.Should().BeTrue();
        result?.SubmissionDeadline.Should().BeAfter(now);
        result?.ComplianceYear.Should().Be(now.GetComplianceYear());
        result?.WasteObligationsBaseAddress.Should()
            .Be($"https://understanding-obligations/producer/{organisationId}/compliance/certificate?year={now.GetComplianceYear()}");
    }

    [TestCase("2026-12-01", 2027)]
    [TestCase("2026-12-01", 2025)]
    [TestCase("2027-01-31T12:00:00", 2026)]
    public async Task CreateViewModel_WhenPrnObligationViewModelHasComplianceYear_UsesItForYearDeadlineAndCertificateUrl(string now, int complianceYear)
    {
        var organisationId = Guid.NewGuid();

        var result = await CsocHelper.CreateViewModel(
            MockFeatureManager.Object,
            isApprovedUser: true,
            new Organisation
            {
                Id = organisationId,
                OrganisationRole = OrganisationRoles.Producer
            },
            DateTime.Parse(now),
            new CsocOptions
            {
                WasteObligationsBaseAddress = "https://understanding-obligations"
            },
            new PrnObligationViewModel { ComplianceYear = complianceYear });

        result!.ComplianceYear.Should().Be(complianceYear);
        result.SubmissionDeadline.Should().Be(new DateTime(complianceYear + 1, 1, 31));
        result.WasteObligationsBaseAddress.Should()
            .Be($"https://understanding-obligations/producer/{organisationId}/compliance/certificate?year={complianceYear}");
    }

    [TestCase("2027-01-31T23:00:00", 2026, false)]
    [TestCase("2027-02-01T00:00:00", 2026, true)]
    [TestCase("2027-02-01T09:00:00", 2026, true)]
    [TestCase("2026-12-01", 2027, false)]
    public async Task CreateViewModel_ShouldSetIsSubmissionDeadlinePassed(string now, int complianceYear, bool expected)
    {
        var result = await CsocHelper.CreateViewModel(
            MockFeatureManager.Object,
            isApprovedUser: true,
            new Organisation
            {
                Id = Guid.NewGuid(),
                OrganisationRole = OrganisationRoles.Producer
            },
            DateTime.Parse(now),
            new CsocOptions { WasteObligationsBaseAddress = "https://understanding-obligations" },
            new PrnObligationViewModel { ComplianceYear = complianceYear });

        result!.IsSubmissionDeadlinePassed.Should().Be(expected);
    }

    [TestCase(null, false)]
    [TestCase(ObligationStatus.NoDataYet, false)]
    [TestCase(ObligationStatus.Met, true)]
    [TestCase(ObligationStatus.NotMet, true)]
    public async Task CreateViewModel_WhenPrnObligationViewModel_ShouldSetObligationSubmittedState(
        ObligationStatus? overallStatus,
        bool expectedSubmissionState)
    {
        var result = await CsocHelper.CreateViewModel(
            MockFeatureManager.Object,
            isApprovedUser: true,
            new Organisation(),
            DateTime.Now,
            new CsocOptions(),
            overallStatus is null ? null : new PrnObligationViewModel
            {
                OverallStatus = overallStatus.Value
            });

        result.Should().NotBeNull();
        result?.IsObligationDataSubmitted.Should().Be(expectedSubmissionState);
    }

    [TestCase(ComplianceDeclarationStatus.Submitted)]
    [TestCase(ComplianceDeclarationStatus.Accepted)]
    [TestCase(ComplianceDeclarationStatus.Cancelled)]
    public async Task CreateViewModel_WhenDeclarationStatusSet_ShouldMapComplianceDeclarationStatus(
        ComplianceDeclarationStatus complianceDeclarationStatus)
    {
        var result = await CsocHelper.CreateViewModel(
            MockFeatureManager.Object,
            isApprovedUser: true,
            new Organisation(),
            DateTime.Now,
            new CsocOptions(),
            new PrnObligationViewModel
            {
                OverallStatus = ObligationStatus.Met,
                ComplianceDeclarationStatus = complianceDeclarationStatus
            });

        result.Should().NotBeNull();
        result?.ComplianceDeclarationStatus.Should().Be(complianceDeclarationStatus);
    }

    [Test]
    public async Task CreateViewModel_WhenPrnObligationViewModelIsNull_ShouldHaveNullComplianceDeclarationStatus()
    {
        var result = await CsocHelper.CreateViewModel(
            MockFeatureManager.Object,
            isApprovedUser: true,
            new Organisation(),
            DateTime.Now,
            new CsocOptions(),
            null);

        result.Should().NotBeNull();
        result?.ComplianceDeclarationStatus.Should().BeNull();
    }

    [TestCase(ComplianceDeclarationStatus.Cancelled)]
    [TestCase(ComplianceDeclarationStatus.Submitted)]
    [TestCase(ComplianceDeclarationStatus.Accepted)]
    public async Task CreateViewModel_WhenOrganisationIsComplianceScheme_ShouldUseStatementUrlWithYear(
        ComplianceDeclarationStatus status)
    {
        var organisationId = Guid.NewGuid();
        var complianceSchemeId = Guid.NewGuid();
        var now = DateTime.Now;
        var session = new RegistrationSession
        {
            SelectedComplianceScheme = new ComplianceSchemeDto
            {
                Id = complianceSchemeId
            }
        };

        var result = await CsocHelper.CreateViewModel(
            MockFeatureManager.Object,
            isApprovedUser: true,
            new Organisation
            {
                Id = organisationId,
                OrganisationRole = OrganisationRoles.ComplianceScheme
            },
            now,
            new CsocOptions
            {
                WasteObligationsBaseAddress = "https://understanding-obligations"
            },
            new PrnObligationViewModel
            {
                OverallStatus = ObligationStatus.Met,
                ComplianceDeclarationStatus = status
            },
            session);

        result.Should().NotBeNull();
        result?.WasteObligationsBaseAddress.Should()
            .Be($"https://understanding-obligations/cso/{complianceSchemeId}/compliance/statement?year={now.GetComplianceYear()}");
    }

    [TestCase(ComplianceDeclarationStatus.Submitted)]
    [TestCase(ComplianceDeclarationStatus.Accepted)]
    public async Task CreateViewModel_WhenOrganisationIsComplianceScheme_AndDeclarationCanBeViewed_ShouldUseStatementDeepLink(
        ComplianceDeclarationStatus status)
    {
        var organisationId = Guid.NewGuid();
        var complianceSchemeId = Guid.NewGuid();
        var complianceDeclarationId = "6830b9d4c7e21f5a8d3e64b2";
        var session = new RegistrationSession
        {
            SelectedComplianceScheme = new ComplianceSchemeDto
            {
                Id = complianceSchemeId
            }
        };

        var result = await CsocHelper.CreateViewModel(
            MockFeatureManager.Object,
            isApprovedUser: true,
            new Organisation
            {
                Id = organisationId,
                OrganisationRole = OrganisationRoles.ComplianceScheme
            },
            DateTime.Now,
            new CsocOptions
            {
                WasteObligationsBaseAddress = "https://understanding-obligations"
            },
            new PrnObligationViewModel
            {
                OverallStatus = ObligationStatus.Met,
                ComplianceDeclarationStatus = status,
                ComplianceDeclarationId = complianceDeclarationId
            },
            session);

        result.Should().NotBeNull();
        result?.WasteObligationsBaseAddress.Should()
            .Be($"https://understanding-obligations/cso/{complianceSchemeId}/compliance/statement/{complianceDeclarationId}");
    }

    [TestCase(ComplianceDeclarationStatus.Submitted)]
    [TestCase(ComplianceDeclarationStatus.Accepted)]
    public async Task CreateViewModel_WhenOrganisationIsDirectProducer_AndDeclarationCanBeViewed_ShouldUseCertificateDeepLink(
        ComplianceDeclarationStatus status)
    {
        var organisationId = Guid.NewGuid();
        var complianceDeclarationId = "6830b9d4c7e21f5a8d3e64b2";

        var result = await CsocHelper.CreateViewModel(
            MockFeatureManager.Object,
            isApprovedUser: true,
            new Organisation
            {
                Id = organisationId,
                OrganisationRole = OrganisationRoles.Producer
            },
            DateTime.Now,
            new CsocOptions
            {
                WasteObligationsBaseAddress = "https://understanding-obligations"
            },
            new PrnObligationViewModel
            {
                OverallStatus = ObligationStatus.Met,
                ComplianceDeclarationStatus = status,
                ComplianceDeclarationId = complianceDeclarationId
            });

        result.Should().NotBeNull();
        result?.WasteObligationsBaseAddress.Should()
            .Be($"https://understanding-obligations/producer/{organisationId}/compliance/certificate/{complianceDeclarationId}");
    }

    [TestCase(ComplianceDeclarationStatus.Submitted)]
    [TestCase(ComplianceDeclarationStatus.Accepted)]
    public async Task CreateViewModel_WhenOrganisationIsDirectProducer_AndDeclarationCanBeViewedWithoutId_ShouldUseCertificateUrlWithYear(
        ComplianceDeclarationStatus status)
    {
        var organisationId = Guid.NewGuid();
        var now = DateTime.Now;

        var result = await CsocHelper.CreateViewModel(
            MockFeatureManager.Object,
            isApprovedUser: true,
            new Organisation
            {
                Id = organisationId,
                OrganisationRole = OrganisationRoles.Producer
            },
            now,
            new CsocOptions
            {
                WasteObligationsBaseAddress = "https://understanding-obligations"
            },
            new PrnObligationViewModel
            {
                OverallStatus = ObligationStatus.Met,
                ComplianceDeclarationStatus = status
            });

        result.Should().NotBeNull();
        result?.WasteObligationsBaseAddress.Should()
            .Be($"https://understanding-obligations/producer/{organisationId}/compliance/certificate?year={now.GetComplianceYear()}");
    }

    [Test]
    [SetUICulture(Language.Welsh)]
    public async Task CreateViewModel_WhenWelsh_ShouldAppendLangToCertificateUrlWithYear()
    {
        var organisationId = Guid.NewGuid();
        var now = DateTime.Now;

        var result = await CsocHelper.CreateViewModel(
            MockFeatureManager.Object,
            isApprovedUser: true,
            new Organisation
            {
                Id = organisationId,
                OrganisationRole = OrganisationRoles.Producer
            },
            now,
            new CsocOptions
            {
                WasteObligationsBaseAddress = "https://understanding-obligations"
            });

        result.Should().NotBeNull();
        result?.WasteObligationsBaseAddress.Should()
            .Be($"https://understanding-obligations/producer/{organisationId}/compliance/certificate?year={now.GetComplianceYear()}&lang=cy");
    }

    [Test]
    [SetUICulture(Language.Welsh)]
    public async Task CreateViewModel_WhenWelsh_ShouldAppendLangToCertificateDeepLink()
    {
        var organisationId = Guid.NewGuid();
        const string complianceDeclarationId = "6830b9d4c7e21f5a8d3e64b2";

        var result = await CsocHelper.CreateViewModel(
            MockFeatureManager.Object,
            isApprovedUser: true,
            new Organisation
            {
                Id = organisationId,
                OrganisationRole = OrganisationRoles.Producer
            },
            DateTime.Now,
            new CsocOptions
            {
                WasteObligationsBaseAddress = "https://understanding-obligations"
            },
            new PrnObligationViewModel
            {
                OverallStatus = ObligationStatus.Met,
                ComplianceDeclarationStatus = ComplianceDeclarationStatus.Submitted,
                ComplianceDeclarationId = complianceDeclarationId
            });

        result.Should().NotBeNull();
        result?.WasteObligationsBaseAddress.Should()
            .Be($"https://understanding-obligations/producer/{organisationId}/compliance/certificate/{complianceDeclarationId}?lang=cy");
    }

    [Test]
    [SetUICulture("cy-GB")]
    public async Task CreateViewModel_WhenWelshRegionCulture_ShouldAppendLangToStatementUrl()
    {
        var organisationId = Guid.NewGuid();
        var complianceSchemeId = Guid.NewGuid();
        var now = DateTime.Now;
        var session = new RegistrationSession
        {
            SelectedComplianceScheme = new ComplianceSchemeDto
            {
                Id = complianceSchemeId
            }
        };

        var result = await CsocHelper.CreateViewModel(
            MockFeatureManager.Object,
            isApprovedUser: true,
            new Organisation
            {
                Id = organisationId,
                OrganisationRole = OrganisationRoles.ComplianceScheme
            },
            now,
            new CsocOptions
            {
                WasteObligationsBaseAddress = "https://understanding-obligations"
            },
            new PrnObligationViewModel
            {
                OverallStatus = ObligationStatus.Met
            },
            session);

        result.Should().NotBeNull();
        result?.WasteObligationsBaseAddress.Should()
            .Be($"https://understanding-obligations/cso/{complianceSchemeId}/compliance/statement?year={now.GetComplianceYear()}&lang=cy");
    }

    [Test]
    public async Task CreateViewModel_WhenOrganisationIsNeitherDirectProducerNorComplianceScheme_ShouldUseBaseAddress()
    {
        var organisationId = Guid.NewGuid();

        var result = await CsocHelper.CreateViewModel(
            MockFeatureManager.Object,
            isApprovedUser: true,
            new Organisation
            {
                Id = organisationId
            },
            DateTime.Now,
            new CsocOptions
            {
                WasteObligationsBaseAddress = "https://understanding-obligations"
            });

        result.Should().NotBeNull();
        result?.WasteObligationsBaseAddress.Should().Be("https://understanding-obligations");
    }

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
    public void ResolveSignOutCallbackUrl_WhenCsocDisabled_ReturnsSignedOutUrl()
    {
        CsocHelper.ResolveSignOutCallbackUrl(
                "/signed-out",
                csocEnabled: false,
                "https://waste-obligations.example")
            .Should().Be("/signed-out");
    }

    [Test]
    public void ResolveSignOutCallbackUrl_WhenCsocEnabled_ReturnsObligationsClearSessionUrl()
    {
        CsocHelper.ResolveSignOutCallbackUrl(
                "/signed-out",
                csocEnabled: true,
                "https://waste-obligations.example")
            .Should().Be("https://waste-obligations.example/clear-session");
    }

    [Test]
    public void ResolveSignOutCallbackUrl_WhenCsocEnabledButObligationsNotConfigured_ReturnsSignedOutUrl()
    {
        CsocHelper.ResolveSignOutCallbackUrl(
                "/signed-out",
                csocEnabled: true,
                wasteObligationsBaseAddress: null)
            .Should().Be("/signed-out");
    }

    [Test]
    public async Task TryGetCsocObligationViewModelAsync_WhenCsocDisabled_ReturnsNull()
    {
        MockFeatureManager.Setup(x => x.IsEnabledAsync(FeatureFlags.CsocEnabled)).ReturnsAsync(false);
        var webApiGatewayClient = new Mock<IWebApiGatewayClient>();
        var logger = new Mock<ILogger>();

        var result = await CsocHelper.TryGetCsocObligationViewModelAsync(
            MockFeatureManager.Object,
            webApiGatewayClient.Object,
            logger.Object,
            2026);

        result.Should().BeNull();
        webApiGatewayClient.Verify(x => x.GetLatestComplianceDeclaration(It.IsAny<int>()), Times.Never);
    }

    [Test]
    public async Task TryGetCsocObligationViewModelAsync_WhenDeclarationMissing_ReturnsEmptyViewModel()
    {
        var webApiGatewayClient = new Mock<IWebApiGatewayClient>();
        webApiGatewayClient.Setup(x => x.GetLatestComplianceDeclaration(2026)).ReturnsAsync((ComplianceDeclarationModel?)null);
        var logger = new Mock<ILogger>();

        var result = await CsocHelper.TryGetCsocObligationViewModelAsync(
            MockFeatureManager.Object,
            webApiGatewayClient.Object,
            logger.Object,
            2026);

        result.Should().NotBeNull();
        result!.ComplianceDeclarationStatus.Should().BeNull();
        result.ComplianceDeclarationId.Should().BeNull();
    }

    [Test]
    public async Task TryGetCsocObligationViewModelAsync_WhenDeclarationExists_MapsStatusAndId()
    {
        var webApiGatewayClient = new Mock<IWebApiGatewayClient>();
        webApiGatewayClient
            .Setup(x => x.GetLatestComplianceDeclaration(2026))
            .ReturnsAsync(new ComplianceDeclarationModel
            {
                Id = "declaration-1",
                Status = ComplianceDeclarationStatus.Submitted
            });
        var logger = new Mock<ILogger>();

        var result = await CsocHelper.TryGetCsocObligationViewModelAsync(
            MockFeatureManager.Object,
            webApiGatewayClient.Object,
            logger.Object,
            2026);

        result.Should().NotBeNull();
        result!.ComplianceDeclarationId.Should().Be("declaration-1");
        result.ComplianceDeclarationStatus.Should().Be(ComplianceDeclarationStatus.Submitted);
    }

    [Test]
    public async Task TryGetCsocObligationViewModelAsync_WhenHttpRequestFails_ReturnsEmptyViewModel()
    {
        var webApiGatewayClient = new Mock<IWebApiGatewayClient>();
        webApiGatewayClient
            .Setup(x => x.GetLatestComplianceDeclaration(2026))
            .ThrowsAsync(new HttpRequestException("boom"));
        var logger = new Mock<ILogger>();

        var result = await CsocHelper.TryGetCsocObligationViewModelAsync(
            MockFeatureManager.Object,
            webApiGatewayClient.Object,
            logger.Object,
            2026);

        result.Should().NotBeNull();
        result!.ComplianceDeclarationStatus.Should().BeNull();
    }

    [Test]
    public async Task TryGetCsocObligationViewModelAsync_WhenJsonFails_ReturnsEmptyViewModel()
    {
        var webApiGatewayClient = new Mock<IWebApiGatewayClient>();
        webApiGatewayClient
            .Setup(x => x.GetLatestComplianceDeclaration(2026))
            .ThrowsAsync(new System.Text.Json.JsonException("bad json"));
        var logger = new Mock<ILogger>();

        var result = await CsocHelper.TryGetCsocObligationViewModelAsync(
            MockFeatureManager.Object,
            webApiGatewayClient.Object,
            logger.Object,
            2026);

        result.Should().NotBeNull();
        result!.ComplianceDeclarationStatus.Should().BeNull();
    }

    [Test]
    public void GetAcceptRejectPrnsUrl_WhenBaseAddressMissing_ShouldBeNull()
    {
        var result = CsocHelper.GetAcceptRejectPrnsUrl(
            null,
            new Organisation
            {
                Id = Guid.NewGuid(),
                OrganisationRole = OrganisationRoles.Producer
            },
            2026,
            null);

        result.Should().BeNull();
    }

    [Test]
    public void GetAcceptRejectPrnsUrl_WhenOrganisationIdMissing_ShouldBeNull()
    {
        var result = CsocHelper.GetAcceptRejectPrnsUrl(
            "https://understanding-obligations",
            new Organisation { OrganisationRole = OrganisationRoles.Producer },
            2026,
            null);

        result.Should().BeNull();
    }

    [Test]
    public void GetAcceptRejectPrnsUrl_WhenDirectProducer_ShouldBuildProducerListUrl()
    {
        var organisationId = Guid.NewGuid();

        var result = CsocHelper.GetAcceptRejectPrnsUrl(
            "https://understanding-obligations/",
            new Organisation
            {
                Id = organisationId,
                OrganisationRole = OrganisationRoles.Producer
            },
            2026,
            null);

        result.Should().Be($"https://understanding-obligations/producer/{organisationId}/prns?year=2026");
    }

    [Test]
    public void GetAcceptRejectPrnsUrl_WhenComplianceScheme_ShouldBuildCsoListUrl()
    {
        var organisationId = Guid.NewGuid();
        var complianceSchemeId = Guid.NewGuid();

        var result = CsocHelper.GetAcceptRejectPrnsUrl(
            "https://understanding-obligations",
            new Organisation
            {
                Id = organisationId,
                OrganisationRole = OrganisationRoles.ComplianceScheme
            },
            2026,
            new RegistrationSession
            {
                SelectedComplianceScheme = new ComplianceSchemeDto { Id = complianceSchemeId }
            });

        result.Should().Be($"https://understanding-obligations/cso/{complianceSchemeId}/prns?year=2026");
    }

    [Test]
    [SetUICulture(Language.Welsh)]
    public void GetAcceptRejectPrnsUrl_WhenWelsh_ShouldAppendLang()
    {
        var organisationId = Guid.NewGuid();

        var result = CsocHelper.GetAcceptRejectPrnsUrl(
            "https://understanding-obligations",
            new Organisation
            {
                Id = organisationId,
                OrganisationRole = OrganisationRoles.Producer
            },
            2026,
            null);

        result.Should().Be($"https://understanding-obligations/producer/{organisationId}/prns?year=2026&lang=cy");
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

        result.Should().Be($"https://understanding-obligations/producer/{organisationId}/obligations/choose-year");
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

        result.Should().Be($"https://understanding-obligations/cso/{complianceSchemeId}/obligations/choose-year");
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

        result.Should().Be($"https://understanding-obligations/cso/{organisationId}/obligations/choose-year");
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

        result.Should().Be($"https://understanding-obligations/producer/{organisationId}/prns/{prnId}?year=2026");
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

        result.Should().Be($"https://understanding-obligations/cso/{complianceSchemeId}/prns/{prnId}?year=2025");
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
