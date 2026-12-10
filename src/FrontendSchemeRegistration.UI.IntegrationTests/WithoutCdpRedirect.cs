namespace FrontendSchemeRegistration.UI.IntegrationTests;

using Microsoft.AspNetCore.Mvc.ApplicationModels;
using FrontendSchemeRegistration.UI.Attributes.ActionFilters;

/// <summary>
///     Takes the redirect to CDP off every action, so that a test can render the packaging page behind it.
/// </summary>
public class WithoutCdpRedirect : IActionModelConvention
{
    public void Apply(ActionModel action)
    {
        foreach (var redirect in action.Filters.OfType<RedirectToCdpAttribute>().ToList())
        {
            action.Filters.Remove(redirect);
        }
    }
}
