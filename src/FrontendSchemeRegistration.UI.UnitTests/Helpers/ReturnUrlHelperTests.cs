namespace FrontendSchemeRegistration.UI.UnitTests.Helpers;

using FluentAssertions;
using FrontendSchemeRegistration.Application.Options;
using FrontendSchemeRegistration.UI.Helpers;
using NUnit.Framework;

[TestFixture]
public class ReturnUrlHelperTests
{
    private static readonly CsocOptions Options = new()
    {
        WasteObligationsBaseAddress = "https://waste-obligations.example/manage-recycling-obligations"
    };

    [TestCase("https://waste-obligations.example/manage-recycling-obligations/producer/abc/obligations?year=2026")]
    [TestCase("https://WASTE-OBLIGATIONS.example/manage-recycling-obligations/cso/abc/obligations/compliance-record?lang=cy")]
    public void GetAllowedReturnUrl_ReturnsTheUrl_WhenItsHostIsAllowed(string returnUrl)
    {
        ReturnUrlHelper.GetAllowedReturnUrl(returnUrl, Options).Should().Be(returnUrl);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    [TestCase("/manage-recycling-obligations/producer/abc/obligations")]
    [TestCase("//evil.example/path")]
    [TestCase("https://evil.example/manage-recycling-obligations")]
    [TestCase("https://other.example/manage-recycling-obligations/producer/abc/obligations")]
    [TestCase("https://waste-obligations.example.evil.example/path")]
    [TestCase("https://waste-obligations.example@evil.example/path")]
    [TestCase("javascript:alert(1)")]
    [TestCase("ftp://waste-obligations.example/path")]
    [TestCase("https:\\\\evil.example")]
    [TestCase("http://waste-obligations.example/manage-recycling-obligations/producer/abc/obligations")]
    public void GetAllowedReturnUrl_ReturnsNull_WhenTheUrlIsNotAnAllowedAbsoluteUrl(string? returnUrl)
    {
        ReturnUrlHelper.GetAllowedReturnUrl(returnUrl, Options).Should().BeNull();
    }

    [Test]
    public void GetAllowedReturnUrl_AllowsTheConfiguredHostOnAnotherPort()
    {
        const string returnUrl = "https://waste-obligations.example:8443/manage-recycling-obligations/producer/abc/obligations";

        ReturnUrlHelper.GetAllowedReturnUrl(returnUrl, Options).Should().Be(returnUrl);
    }

    [Test]
    public void GetAllowedReturnUrl_ReturnsNull_ForASubdomainOfTheConfiguredHost()
    {
        ReturnUrlHelper.GetAllowedReturnUrl("https://evil.waste-obligations.example/path", Options).Should().BeNull();
    }

    [Test]
    public void GetAllowedReturnUrl_AllowsHttp_OnlyForLocalhost()
    {
        var local = new CsocOptions { WasteObligationsBaseAddress = "https://localhost:8015/manage-recycling-obligations" };

        ReturnUrlHelper.GetAllowedReturnUrl("http://localhost:3000/producer/abc/obligations", local)
            .Should().Be("http://localhost:3000/producer/abc/obligations");
    }

    [Test]
    public void GetAllowedReturnUrl_ReturnsNull_WhenNoHostIsConfigured()
    {
        ReturnUrlHelper.GetAllowedReturnUrl("https://waste-obligations.example/path", new CsocOptions()).Should().BeNull();
    }
}
