namespace FrontendSchemeRegistration.UI.Helpers;

using System.Globalization;
using FrontendSchemeRegistration.UI.Constants;
using Microsoft.AspNetCore.Http;

/// <summary>
///     Translates the search, sort, filter and page of a packaging PRN list address into the query the CDP list reads.
///     The CDP list only shows notes awaiting acceptance, so a status filter has nothing to become, and neither do the
///     December Waste and issuer sorts. Those are dropped.
/// </summary>
public static class CdpPrnListQuery
{
    private static readonly Dictionary<string, string> Sorts = new(StringComparer.OrdinalIgnoreCase)
    {
        [PrnConstants.Sorts.IssueDateDesc] = "IssuedAtDescending",
        [PrnConstants.Sorts.IssueDateAsc] = "IssuedAtAscending",
        [PrnConstants.Sorts.MaterialDesc] = "MaterialDescending",
        [PrnConstants.Sorts.MaterialAsc] = "MaterialAscending",
        [PrnConstants.Sorts.TonnageDesc] = "TonnageDescending",
        [PrnConstants.Sorts.TonnageAsc] = "TonnageAscending"
    };

    private static readonly Dictionary<string, string> Materials = new(StringComparer.OrdinalIgnoreCase)
    {
        [PrnConstants.Filters.AwaitingAluminium] = "Aluminium",
        [PrnConstants.Filters.AwaitingGlassOther] = "Glass",
        [PrnConstants.Filters.AwaitingGlassMelt] = "GlassRemelt",
        [PrnConstants.Filters.AwaitngPaperFiber] = "Paper",
        [PrnConstants.Filters.AwaitngPlastic] = "Plastic",
        [PrnConstants.Filters.AwaitngSteel] = "Steel",
        [PrnConstants.Filters.AwaitngWood] = "Wood"
    };

    public static Dictionary<string, string?> From(IQueryCollection query)
    {
        var cdpQuery = new Dictionary<string, string?>();

        var search = query["search"].ToString().Trim();
        if (search.Length > 0)
        {
            cdpQuery["search"] = search;
        }

        if (Sorts.TryGetValue(query["sortBy"].ToString(), out var sort))
        {
            cdpQuery["sort"] = sort;
        }

        if (Materials.TryGetValue(query["filterBy"].ToString(), out var material))
        {
            cdpQuery["material"] = material;
        }

        // The CDP list rejects a page below 1.
        if (int.TryParse(query["page"], NumberStyles.None, CultureInfo.InvariantCulture, out var page) && page > 0)
        {
            cdpQuery["page"] = page.ToString(CultureInfo.InvariantCulture);
        }

        return cdpQuery;
    }
}
