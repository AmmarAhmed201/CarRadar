using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using CarRadar.Scraping.Parsing;

namespace CarRadar.Scraping.Adapters.ContactCars;

/// <summary>
/// Reads ContactCars result pages (/en/used-cars?page=N). The page has no ad links in its HTML (the cards are
/// drawn in the browser), but its Next.js payload carries a schema.org ItemList of the page's cars (25 per page)
/// with price, year, km, brand, model and the ad URL /en/used-cars/{make-model}/{id}. Location, gearbox and
/// fuel are not in it, so they stay empty.
/// </summary>
public static partial class ContactCarsParser
{
    public static IReadOnlyList<RawListing> ParseResultPage(string html, Uri pageUri)
    {
        // The list can also be in a normal JSON-LD script tag; take whichever the page has.
        var nodes = SchemaOrgCar.JsonLdNodes(html)
            .Concat(NextFlightPayload.FindObjects(NextFlightPayload.Extract(html), "\"@type\":\"ItemList\""));

        var listings = new List<RawListing>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var list in nodes.Where(n => Json.HasType(n, "ItemList")))
        {
            foreach (var element in (list["itemListElement"] as JsonArray)?.OfType<JsonObject>() ?? Enumerable.Empty<JsonObject>())
            {
                var car = element["item"] as JsonObject ?? element;
                if (!Json.HasType(car, "Car") && !Json.HasType(car, "Vehicle"))
                {
                    continue;
                }

                var url = Json.Text(car["url"]);
                if (url == null || !Uri.TryCreate(pageUri, url, out var adUri) || ExternalIdFromUrl(adUri) is not { } id)
                {
                    continue;
                }

                if (seen.Add(adUri.AbsoluteUri))
                {
                    listings.Add(SchemaOrgCar.ToRawListing(car, adUri.AbsoluteUri, id));
                }
            }
        }

        return listings;
    }

    /// <summary>The hex id at the end: /en/used-cars/bmw-520i/a705cc3141ab.</summary>
    public static string? ExternalIdFromUrl(Uri uri)
    {
        if (!uri.Host.EndsWith("contactcars.com", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var match = AdPath().Match(uri.AbsolutePath);
        return match.Success ? match.Groups["id"].Value : null;
    }

    [GeneratedRegex(@"^/(?:ar|en)/used-cars/[a-z0-9_-]+/(?<id>[0-9a-f]{6,})/?$", RegexOptions.IgnoreCase)]
    private static partial Regex AdPath();
}
