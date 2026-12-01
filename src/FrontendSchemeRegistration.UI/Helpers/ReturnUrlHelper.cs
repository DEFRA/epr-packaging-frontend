namespace FrontendSchemeRegistration.UI.Helpers;

using FrontendSchemeRegistration.Application.Options;

/// <summary>
///     Checks a returnUrl sent by another service before it is used as a link, so that it can only lead back, over
///     https (http only on this machine), to the EPR Next Gen (waste obligations) frontend: the host of
///     <see cref="CsocOptions.WasteObligationsBaseAddress" />, the address this service already links to.
/// </summary>
public static class ReturnUrlHelper
{
    public static string? GetAllowedReturnUrl(string? returnUrl, CsocOptions options)
    {
        if (string.IsNullOrWhiteSpace(returnUrl)
            || !Uri.TryCreate(returnUrl, UriKind.Absolute, out var uri)
            || !(uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback))
            || !string.IsNullOrEmpty(uri.UserInfo)
            || !Uri.TryCreate(options.WasteObligationsBaseAddress, UriKind.Absolute, out var wasteObligations))
        {
            return null;
        }

        return string.Equals(uri.Host, wasteObligations.Host, StringComparison.OrdinalIgnoreCase) ? returnUrl : null;
    }
}
