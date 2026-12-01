namespace FrontendSchemeRegistration.UI.Sessions;

using Constants;
using Microsoft.AspNetCore.Localization;

public class SessionRequestCultureProvider : RequestCultureProvider
{
    private const string LanguageQueryKey = "lang";

    public override async Task<ProviderCultureResult?> DetermineProviderCultureResult(HttpContext httpContext)
    {
        // A supported ?lang= (from a link in another service) wins, and is kept for the rest of the visit
        var requested = httpContext.Request.Query[LanguageQueryKey].LastOrDefault()?.Trim().ToLowerInvariant();
        if (requested is Language.English or Language.Welsh)
        {
            httpContext.Session.SetString(Language.SessionLanguageKey, requested);
            return await Task.FromResult(new ProviderCultureResult(requested));
        }

        var culture = httpContext.Session.Get(Language.SessionLanguageKey) == null ? Language.English : httpContext.Session.GetString(Language.SessionLanguageKey);
        return await Task.FromResult(new ProviderCultureResult(culture));
    }
}