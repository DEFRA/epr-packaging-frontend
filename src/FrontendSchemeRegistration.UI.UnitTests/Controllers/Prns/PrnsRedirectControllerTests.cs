namespace FrontendSchemeRegistration.UI.UnitTests.Controllers.Prns;

using System.Reflection;
using FluentAssertions;
using FrontendSchemeRegistration.Application.Constants;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using UI.Controllers.Prns;

[TestFixture]
public class PrnsRedirectControllerTests
{
    private static IEnumerable<MethodInfo> Actions() =>
        typeof(PrnsRedirectController).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);

    [Test]
    public void EveryAction_ReachedWithoutAPageToRedirectTo_GoesToTheAccountHome()
    {
        var controller = new PrnsRedirectController();

        foreach (var action in Actions())
        {
            var result = action.Invoke(controller, null);

            result.Should().BeOfType<RedirectResult>($"{action.Name} sends the user on");
            ((RedirectResult)result!).Url.Should().Be($"~{PagePaths.Root}", action.Name);
        }
    }

    [Test]
    public void EveryAction_HasARoute_AndIsReachedByAPageLoad()
    {
        Actions().Should().NotBeEmpty();
        foreach (var action in Actions())
        {
            action.GetCustomAttribute<RouteAttribute>().Should().NotBeNull(action.Name);
            action.GetCustomAttributes<HttpMethodAttribute>().Select(a => a.HttpMethods.Single())
                .Should().Contain("GET", action.Name);
        }
    }

    [TestCase(PagePaths.Prns.ConfirmAccept)]
    [TestCase(PagePaths.Prns.ConfirmReject)]
    [TestCase(PagePaths.Prns.BeforeAskToAcceptMany)]
    [TestCase(PagePaths.Prns.ConfirmAcceptMany)]
    [TestCase(PagePaths.Prns.ShowAwaitingAcceptance)]
    [TestCase(PagePaths.Prns.ChooseYear)]
    public void TheAddressOfAFormSentFromAnOpenPage_AcceptsAPost_AndGoesToTheAccountHome(string route)
    {
        var action = Actions().Single(a => a.GetCustomAttribute<RouteAttribute>()!.Template == route);

        action.GetCustomAttributes<HttpMethodAttribute>().SelectMany(a => a.HttpMethods).Should().Contain("POST");
        ((RedirectResult)action.Invoke(new PrnsRedirectController(), null)!).Url.Should().Be($"~{PagePaths.Root}");
    }
}
