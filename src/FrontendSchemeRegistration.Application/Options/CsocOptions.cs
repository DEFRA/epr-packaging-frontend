namespace FrontendSchemeRegistration.Application.Options;

using System.Diagnostics.CodeAnalysis;

[ExcludeFromCodeCoverage]
public class CsocOptions
{
    public const string ConfigSection = "Csoc";
    
    public string? WasteObligationsBaseAddress { get; set; }

    /// <summary>
    ///     Hosts a returnUrl may point at, besides the host of <see cref="WasteObligationsBaseAddress" />.
    /// </summary>
    public string[] ReturnUrlAllowedHosts { get; set; } = [];
}