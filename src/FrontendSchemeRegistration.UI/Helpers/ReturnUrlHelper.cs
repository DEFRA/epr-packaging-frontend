namespace FrontendSchemeRegistration.UI.Helpers;

using FrontendSchemeRegistration.Application.Options;

/// <summary>
///     Checks a returnUrl sent by another service before it is used as a link, so that it can only lead back, over
///     https (http only on this machine), to an allowed host: the host of the EPR Next Gen (waste obligations) frontend, or one listed in
///     <see cref="CsocOptions.ReturnUrlAllowedHosts" />.
/// </summary>
public static class ReturnUrlHelper
{
    public static string? GetAllowedReturnUrl(string? returnUrl, CsocOptions options)
    {
        if (string.IsNullOrWhiteSpace(returnUrl)
            || !Uri.TryCreate(returnUrl, UriKind.Absolute, out var uri)
            || !(uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback))
            || !string.IsNullOrEmpty(uri.UserInfo))
        {
            return null;
        }

        return AllowedHosts(options).Contains(uri.Host, StringComparer.OrdinalIgnoreCase) ? returnUrl : null;
    }

    private static IEnumerable<string> AllowedHosts(CsocOptions options)
    {
        if (Uri.TryCreate(options.WasteObligationsBaseAddress, UriKind.Absolute, out var baseAddress))
        {
            yield return baseAddress.Host;
        }

        foreach (var host in options.ReturnUrlAllowedHosts ?? [])
        {
            yield return host;
        }
    }
}
