using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using AngleSharp.Html.Dom;
using AngleSharp.Html.Parser;

namespace CarRadar.Scraping.Adapters.Biddex;

/// <summary>
/// Reads Biddex pages. The used-cars index (/ar/cars/used?page=N) lists ads as links to
/// /ar/product/{slug}-{id}/details; each ad page carries a schema.org Car in JSON-LD with one Offer.
/// The index's own JSON-LD only has model groups with price ranges (AggregateOffer), which are not ads,
/// so it is not used.
/// </summary>
public static partial class BiddexParser
{
    private static readonly HtmlParser HtmlParser = new();

    /// <summary>
    /// Ad links in the results grid: the section that holds the pagination bar. The "featured" strip above it
    /// repeats on every page, including pages past the end, so it is ignored. Empty past the last page.
    /// </summary>
    public static IReadOnlyList<Uri> ParseListPage(string html, Uri pageUri)
    {
        var document = HtmlParser.ParseDocument(html);
        var pagination = document.QuerySelector("nav[aria-label='pagination navigation']");
        var grid = pagination?.Closest("section");
        if (grid == null)
        {
            return Array.Empty<Uri>();
        }

        var links = new List<Uri>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var anchor in grid.QuerySelectorAll("a[href]").OfType<IHtmlAnchorElement>())
        {
            var href = anchor.GetAttribute("href");
            if (href == null || !Uri.TryCreate(pageUri, href, out var uri) || !IsAdUrl(uri))
            {
                continue;
            }

            var clean = new UriBuilder(uri) { Query = string.Empty, Fragment = string.Empty }.Uri;
            if (seen.Add(clean.AbsoluteUri))
            {
                links.Add(clean);
            }
        }

        return links;
    }

    public static bool IsAdUrl(Uri uri) =>
        uri.Host.EndsWith("biddex.com", StringComparison.OrdinalIgnoreCase) && AdPath().IsMatch(uri.AbsolutePath);

    /// <summary>Biddex's numeric ad id, the number at the end of the slug ("…-black-gasoline-13096/details").</summary>
    public static string? ExternalIdFromUrl(Uri uri)
    {
        var match = AdPath().Match(uri.AbsolutePath);
        return match.Success ? match.Groups["id"].Value : null;
    }

    /// <summary>
    /// The ad as its page describes it, or null when the page has no Car/Product JSON-LD (layout changed, or not
    /// an ad). Values are copied as written; the normalizer parses them.
    /// </summary>
    public static RawListing? ParseDetailPage(string html, Uri pageUri)
    {
        var document = HtmlParser.ParseDocument(html);
        var nodes = document.QuerySelectorAll("script[type='application/ld+json']")
            .Select(s => TryParseJson(s.TextContent))
            .SelectMany(Nodes)
            .ToList();
        var car = nodes.FirstOrDefault(n => HasType(n, "Car") || HasType(n, "Vehicle"))
                  ?? nodes.FirstOrDefault(n => HasType(n, "Product") && n["offers"] is JsonObject);
        if (car == null)
        {
            return null;
        }

        var offer = car["offers"] as JsonObject;
        var isSingleOffer = offer != null && HasType(offer, "Offer");

        var mileage = car["mileageFromOdometer"] as JsonObject;
        var mileageUnit = Text(mileage?["unitCode"]);
        // KMT = kilometres. Miles (SMI) or an unknown unit would be wrong in a km column, so they stay in RawJson only.
        var kilometersText = mileage != null && (mileageUnit == null || mileageUnit.Equals("KMT", StringComparison.OrdinalIgnoreCase))
            ? Text(mileage["value"])
            : null;

        return new RawListing
        {
            ExternalId = ExternalIdFromUrl(pageUri),
            SourceUrl = pageUri.AbsoluteUri,
            Title = Title(Text(car["name"])),
            Make = Text(car["brand"] is JsonObject brand ? brand["name"] : car["brand"]),
            Model = Text(car["model"]),
            Trim = Property(car, "Classification"),
            // An AggregateOffer is a range over several cars, not this car's price.
            PriceValue = isSingleOffer ? Number(offer!["price"]) : null,
            PriceCurrency = isSingleOffer ? Text(offer!["priceCurrency"]) : null,
            PriceText = isSingleOffer ? Text(offer!["price"]) : null,
            YearText = Text(car["vehicleModelDate"]) ?? Text(car["productionDate"]),
            KilometersText = kilometersText,
            TransmissionText = Text(car["vehicleTransmission"]),
            FuelTypeText = Text(car["fuelType"]) ?? Text((car["vehicleEngine"] as JsonObject)?["fuelType"]),
            BodyType = Text(car["bodyType"]),
            Color = Text(car["color"]),
            SellerTypeText = Property(car, "Listing Source"),
            ImageUrl = FirstImage(car["image"]),
            RawJson = RawJson(car)
        };
    }

    /// <summary>"بي ام دبليو 318i 2017 … — مستعملة مقابل ١٬٤٠٠٬٠٠٠ ج.م." → the part before the dash.</summary>
    private static string? Title(string? name)
    {
        if (name == null)
        {
            return null;
        }

        var dash = name.IndexOf(" — ", StringComparison.Ordinal);
        return (dash > 0 ? name[..dash] : name).Trim();
    }

    private static string? Property(JsonObject car, string name) =>
        (car["additionalProperty"] as JsonArray)?
        .OfType<JsonObject>()
        .Where(p => string.Equals(Text(p["name"]), name, StringComparison.OrdinalIgnoreCase))
        .Select(p => Text(p["value"]))
        .FirstOrDefault(v => v != null);

    private static string? FirstImage(JsonNode? image)
    {
        return image switch
        {
            JsonValue value => Text(value),
            JsonObject obj => Text(obj["contentUrl"]) ?? Text(obj["url"]),
            JsonArray array => array
                .OrderByDescending(i => i is JsonObject o && o["representativeOfPage"]?.GetValueKind() == JsonValueKind.True)
                .Select(FirstImage)
                .FirstOrDefault(u => u != null),
            _ => null
        };
    }

    /// <summary>The Car node minus the photo list and the seller's name and phone, which we have no use for.</summary>
    private static string RawJson(JsonObject car)
    {
        var copy = (JsonObject)car.DeepClone();
        copy.Remove("image");
        if (copy["offers"] is JsonObject offers)
        {
            offers.Remove("seller");
        }

        return copy.ToJsonString(new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
    }

    private static JsonNode? TryParseJson(string json)
    {
        try
        {
            return JsonNode.Parse(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static IEnumerable<JsonObject> Nodes(JsonNode? root)
    {
        switch (root)
        {
            case JsonArray array:
                foreach (var node in array.SelectMany(Nodes))
                {
                    yield return node;
                }
                break;
            case JsonObject obj when obj["@graph"] is JsonArray graph:
                foreach (var node in graph.SelectMany(Nodes))
                {
                    yield return node;
                }
                break;
            case JsonObject obj:
                yield return obj;
                break;
        }
    }

    private static bool HasType(JsonObject node, string type) => node["@type"] switch
    {
        JsonValue value => string.Equals(Text(value), type, StringComparison.OrdinalIgnoreCase),
        JsonArray array => array.Any(t => string.Equals(Text(t), type, StringComparison.OrdinalIgnoreCase)),
        _ => false
    };

    private static string? Text(JsonNode? node)
    {
        if (node is not JsonValue value)
        {
            return null;
        }

        var text = value.GetValueKind() switch
        {
            JsonValueKind.String => value.GetValue<string>(),
            JsonValueKind.Number => value.ToJsonString(),
            _ => null
        };
        return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }

    private static decimal? Number(JsonNode? node)
    {
        if (node is not JsonValue value)
        {
            return null;
        }

        return value.GetValueKind() switch
        {
            JsonValueKind.Number => value.GetValue<decimal>(),
            // Only plain invariant numbers ("1400000", "1400000.00"); anything else is left to the text parser.
            JsonValueKind.String when decimal.TryParse(value.GetValue<string>(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var d) => d,
            _ => null
        };
    }

    [GeneratedRegex(@"^/(?:(?:ar|en)/)?product/(?<slug>[^/]*?-(?<id>\d+))/details/?$", RegexOptions.IgnoreCase)]
    private static partial Regex AdPath();
}
