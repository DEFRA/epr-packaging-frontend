namespace FrontendSchemeRegistration.UI.UnitTests.Controllers;

using System.Security.Claims;
using Application.Constants;
using Application.DTOs.UserAccount;
using Application.Options;
using Application.Services.Interfaces;
using EPR.Common.Authorization.Services.Interfaces;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.FeatureManagement;
using Moq;
using UI.Constants;
using UI.Controllers;

public class FinancialServicesSupplierControllerTests
{
    private const string FssUrl = "https://fss.example.test/";
    private const string OrgIdsProperty = "OrgIds";
    private static readonly Guid UserId = Guid.NewGuid();

    private Mock<IUserAccountService> _userAccountService;
    private Mock<IGraphService> _graphService;
    private Mock<IFeatureManager> _featureManager;
    private FinancialServicesSupplierController _systemUnderTest;

    [SetUp]
    public void SetUp()
    {
        _userAccountService = new Mock<IUserAccountService>();
        _graphService = new Mock<IGraphService>();
        _featureManager = new Mock<IFeatureManager>();

        _featureManager
            .Setup(x => x.IsEnabledAsync(FeatureFlags.EnableFssOrgIdsCheck))
            .ReturnsAsync(true);

        _userAccountService
            .Setup(x => x.GetUserAccount())
            .ReturnsAsync(BuildAccount("ApprovedPerson", "100474", "200123"));

        BuildController(tokenOrgIds: null);
    }

    [Test]
    public async Task Get_WhenFlagDisabled_RedirectsToConfiguredUrl_AndMakesNoCalls()
    {
        _featureManager
            .Setup(x => x.IsEnabledAsync(FeatureFlags.EnableFssOrgIdsCheck))
            .ReturnsAsync(false);

        var result = await _systemUnderTest.Get();

        AssertRedirectsToFss(result);
        _userAccountService.Verify(x => x.GetUserAccount(), Times.Never);
        _graphService.VerifyNoOtherCalls();
    }

    [Test]
    public async Task Get_WhenTokenAlreadyHasExpectedOrgIds_DoesNotCallGraph()
    {
        BuildController(tokenOrgIds: "100474,200123");

        var result = await _systemUnderTest.Get();

        AssertRedirectsToFss(result);
        _graphService.VerifyNoOtherCalls();
    }

    [Test]
    public async Task Get_WhenTokenHasSameOrgIdsInDifferentOrder_DoesNotCallGraph()
    {
        BuildController(tokenOrgIds: "200123, 100474");

        var result = await _systemUnderTest.Get();

        AssertRedirectsToFss(result);
        _graphService.VerifyNoOtherCalls();
    }

    [Test]
    public async Task Get_WhenOrgIdsMissingFromTokenAndDirectory_PatchesDirectoryWithExpectedValue()
    {
        _graphService
            .Setup(x => x.QueryUserProperty(UserId, OrgIdsProperty, It.IsAny<CancellationToken>()))
            .ReturnsAsync((string?)null);

        var result = await _systemUnderTest.Get();

        AssertRedirectsToFss(result);
        _graphService.Verify(
            x => x.PatchUserProperty(UserId, OrgIdsProperty, "100474,200123", It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Test]
    public async Task Get_WhenTokenStaleButDirectoryCorrect_DoesNotPatch()
    {
        BuildController(tokenOrgIds: "100474");
        _graphService
            .Setup(x => x.QueryUserProperty(UserId, OrgIdsProperty, It.IsAny<CancellationToken>()))
            .ReturnsAsync("100474,200123");

        var result = await _systemUnderTest.Get();

        AssertRedirectsToFss(result);
        _graphService.Verify(
            x => x.PatchUserProperty(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Test]
    public async Task Get_WhenDirectoryHasDifferentOrgIds_PatchesDirectory()
    {
        _graphService
            .Setup(x => x.QueryUserProperty(UserId, OrgIdsProperty, It.IsAny<CancellationToken>()))
            .ReturnsAsync("999999");

        var result = await _systemUnderTest.Get();

        AssertRedirectsToFss(result);
        _graphService.Verify(
            x => x.PatchUserProperty(UserId, OrgIdsProperty, "100474,200123", It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Test]
    public async Task Get_WhenUserHasNoServiceRoleAndNoOrgIds_DoesNotCallGraph()
    {
        _userAccountService
            .Setup(x => x.GetUserAccount())
            .ReturnsAsync(BuildAccount(serviceRole: null, "100474"));

        var result = await _systemUnderTest.Get();

        AssertRedirectsToFss(result);
        _graphService.VerifyNoOtherCalls();
    }

    [Test]
    public async Task Get_WhenNoUserAccountFound_RedirectsWithoutCallingGraph()
    {
        _userAccountService
            .Setup(x => x.GetUserAccount())
            .ReturnsAsync((UserAccountDto?)null);

        var result = await _systemUnderTest.Get();

        AssertRedirectsToFss(result);
        _graphService.VerifyNoOtherCalls();
    }

    [Test]
    public async Task Get_WhenUserAccountServiceThrows_StillRedirects()
    {
        _userAccountService
            .Setup(x => x.GetUserAccount())
            .ThrowsAsync(new HttpRequestException("facade down"));

        var result = await _systemUnderTest.Get();

        AssertRedirectsToFss(result);
        _graphService.VerifyNoOtherCalls();
    }

    [Test]
    public async Task Get_WhenGraphQueryThrows_StillRedirects()
    {
        _graphService
            .Setup(x => x.QueryUserProperty(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("graph down"));

        var result = await _systemUnderTest.Get();

        AssertRedirectsToFss(result);
    }

    [Test]
    public async Task Get_WhenGraphPatchThrows_StillRedirects()
    {
        _graphService
            .Setup(x => x.PatchUserProperty(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("graph down"));

        var result = await _systemUnderTest.Get();

        AssertRedirectsToFss(result);
    }

    private static void AssertRedirectsToFss(IActionResult result)
    {
        result.Should().BeOfType<RedirectResult>()
            .Which.Url.Should().Be(FssUrl);
    }

    private static UserAccountDto BuildAccount(string? serviceRole, params string[] organisationNumbers) => new()
    {
        User = new User
        {
            Id = UserId,
            ServiceRole = serviceRole,
            Organisations = organisationNumbers
                .Select(n => new Organisation { OrganisationNumber = n })
                .ToList()
        }
    };

    private void BuildController(string? tokenOrgIds)
    {
        var claims = new List<Claim>();
        if (tokenOrgIds is not null)
        {
            claims.Add(new Claim(CustomClaimTypes.OrganisationIds, tokenOrgIds));
        }

        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"))
        };

        _systemUnderTest = new FinancialServicesSupplierController(
            _userAccountService.Object,
            _graphService.Object,
            _featureManager.Object,
            Options.Create(new ExternalUrlOptions { FinancialServicesSupplier = FssUrl }),
            NullLogger<FinancialServicesSupplierController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext }
        };
    }
}