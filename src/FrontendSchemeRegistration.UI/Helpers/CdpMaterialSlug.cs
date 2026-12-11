namespace FrontendSchemeRegistration.UI.Helpers;

using FrontendSchemeRegistration.Application.Enums;

/// <summary>
///     The name the Waste Obligations (CDP) service uses in a material page's address. It is case sensitive and has one
///     page for all glass.
/// </summary>
public static class CdpMaterialSlug
{
    private static readonly Dictionary<string, string> Slugs = new(StringComparer.OrdinalIgnoreCase)
    {
        [nameof(MaterialType.Aluminium)] = "aluminium",
        [nameof(MaterialType.Glass)] = "glass",
        [nameof(MaterialType.GlassRemelt)] = "glass",
        [nameof(MaterialType.RemainingGlass)] = "glass",
        [nameof(MaterialType.Paper)] = "paper",
        [nameof(MaterialType.Plastic)] = "plastic",
        [nameof(MaterialType.Steel)] = "steel",
        [nameof(MaterialType.Wood)] = "wood"
    };

    /// <summary>
    ///     The CDP name for a material from an Azure address, or null when CDP has no page for it.
    /// </summary>
    public static string? From(string? material) => material is null ? null : Slugs.GetValueOrDefault(material);
}
