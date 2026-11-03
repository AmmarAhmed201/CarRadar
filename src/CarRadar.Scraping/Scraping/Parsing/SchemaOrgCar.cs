using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using AngleSharp.Html.Parser;

namespace CarRadar.Scraping.Parsing;

/// <summary>
/// Reads a schema.org Car (or Vehicle / Product with one Offer) as most car sites publish it in JSON-LD.
/// Values are copied as written; the normalizer parses them. Nothing is filled in that the object does not say.
/// </summary>
public static partial class SchemaOrgCar
{
    private static readonly HtmlParser HtmlParser = new();

    /// <summary>Every JSON-LD object on the page, with @graph and arrays flattened.</summary>
    public static List<JsonObject> JsonLdNodes(string html) =>
        HtmlParser.ParseDocument(html)
            .QuerySelectorAll("script[type='application/ld+json']")
            .Select(s => Json.TryParse(s.TextContent))
            .SelectMany(Json.Flatten)
            .ToList();

    /// <summary>The page's own car: the first Car/Vehicle node, else a Product that has an offer.</summary>
    public static JsonObject? FindCar(IReadOnlyList<JsonObject> nodes) =>
        nodes.FirstOrDefault(n => Json.HasType(n, "Car") || Json.HasType(n, "Vehicle"))
        ?? nodes.FirstOrDefault(n => Json.HasType(n, "Product") && n["offers"] is JsonObject);

    /// <param name="car">The Car node.</param>
    /// <param name="sourceUrl">Where the ad lives (the car's own url when it has one, else the page).</param>
    public static RawListing ToRawListing(JsonObject car, string sourceUrl, string? externalId)
    {
        var offer = car["offers"] as JsonObject;
        // An AggregateOffer is a range over several cars, not this car's price.
        var isSingleOffer = offer != null && Json.HasType(offer, "Offer");

        var mileage = car["mileageFromOdometer"] as JsonObject;
        var mileageUnit = Json.Text(mileage?["unitCode"]);
        // KMT = kilometres. Miles (SMI) or an unknown unit would be wrong in a km column, so they stay in RawJson only.
        var kilometersText = mileage != null && (mileageUnit == null || mileageUnit.Equals("KMT", StringComparison.OrdinalIgnoreCase))
            ? Json.Text(mileage["value"])
            : null;

        return new RawListing
        {
            ExternalId = externalId,
            SourceUrl = sourceUrl,
            Title = Json.Text(car["name"]),
            Make = Json.Text(car["brand"] is JsonObject brand ? brand["name"] : car["brand"]),
            Model = Json.Text(car["model"]),
            PriceValue = isSingleOffer ? Json.Number(offer!["price"]) : null,
            PriceCurrency = isSingleOffer ? Json.Text(offer!["priceCurrency"]) : null,
            PriceText = isSingleOffer ? Json.Text(offer!["price"]) : null,
            YearText = Json.Text(car["vehicleModelDate"]) ?? Json.Text(car["productionDate"]),
            KilometersText = kilometersText,
            TransmissionText = SchemaValue(Json.Text(car["vehicleTransmission"])),
            FuelTypeText = SchemaValue(Json.Text(car["fuelType"]) ?? Json.Text((car["vehicleEngine"] as JsonObject)?["fuelType"])),
            BodyType = Json.Text(car["bodyType"]),
            Color = Json.Text(car["color"]),
            SellerTypeText = Json.HasType(offer?["seller"] as JsonObject, "AutoDealer") ? "dealer" : null,
            ImageUrl = FirstImage(car["image"]),
            RawJson = Json.Compact(car, "image", "logo")
        };
    }

    /// <summary>A name/value from additionalProperty ("Classification" → "اكسكلوسف").</summary>
    public static string? Property(JsonObject car, string name) =>
        (car["additionalProperty"] as JsonArray)?
        .OfType<JsonObject>()
        .Where(p => string.Equals(Json.Text(p["name"]), name, StringComparison.OrdinalIgnoreCase))
        .Select(p => Json.Text(p["value"]))
        .FirstOrDefault(v => v != null);

    /// <summary>"https://schema.org/AutomaticTransmission" → "Automatic"; "https://schema.org/Gasoline" → "Gasoline".</summary>
    public static string? SchemaValue(string? value)
    {
        if (value == null)
        {
            return null;
        }

        var match = SchemaUrl().Match(value);
        if (!match.Success)
        {
            return value;
        }

        var name = match.Groups["name"].Value;
        return name.EndsWith("Transmission", StringComparison.Ordinal) && name.Length > "Transmission".Length
            ? name[..^"Transmission".Length]
            : name;
    }

    private static string? FirstImage(JsonNode? image) => image switch
    {
        JsonValue value => Json.Text(value),
        JsonObject obj => Json.Text(obj["contentUrl"]) ?? Json.Text(obj["url"]),
        JsonArray array => array
            .OrderByDescending(i => i is JsonObject o && o["representativeOfPage"]?.GetValueKind() == JsonValueKind.True)
            .Select(FirstImage)
            .FirstOrDefault(u => u != null),
        _ => null
    };

    [GeneratedRegex(@"^https?://schema\.org/(?<name>[A-Za-z]+)$")]
    private static partial Regex SchemaUrl();
}

/// <summary>Small JSON helpers shared by the parsers.</summary>
public static class Json
{
    private static readonly JsonSerializerOptions Readable = new()
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static JsonNode? TryParse(string json)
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

    public static IEnumerable<JsonObject> Flatten(JsonNode? root)
    {
        switch (root)
        {
            case JsonArray array:
                foreach (var node in array.SelectMany(Flatten))
                {
                    yield return node;
                }
                break;
            case JsonObject obj when obj["@graph"] is JsonArray graph:
                foreach (var node in graph.SelectMany(Flatten))
                {
                    yield return node;
                }
                break;
            case JsonObject obj:
                yield return obj;
                break;
        }
    }

    public static bool HasType(JsonObject? node, string type) => node?["@type"] switch
    {
        JsonValue value => string.Equals(Text(value), type, StringComparison.OrdinalIgnoreCase),
        JsonArray array => array.Any(t => string.Equals(Text(t), type, StringComparison.OrdinalIgnoreCase)),
        _ => false
    };

    /// <summary>A string or number as trimmed text; null for anything else, empty strings and Next.js "$undefined".</summary>
    public static string? Text(JsonNode? node)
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
        return string.IsNullOrWhiteSpace(text) || text == "$undefined" ? null : text.Trim();
    }

    /// <summary>A JSON number, or a string holding a plain invariant number ("1400000", "1400000.00").</summary>
    public static decimal? Number(JsonNode? node)
    {
        if (node is not JsonValue value)
        {
            return null;
        }

        return value.GetValueKind() switch
        {
            JsonValueKind.Number => value.GetValue<decimal>(),
            JsonValueKind.String when decimal.TryParse(value.GetValue<string>(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var d) => d,
            _ => null
        };
    }

    /// <summary>The node as compact JSON without the named (bulky or personal) properties, for RawJson.</summary>
    public static string Compact(JsonObject node, params string[] drop)
    {
        var copy = (JsonObject)node.DeepClone();
        foreach (var name in drop)
        {
            copy.Remove(name);
        }

        // The seller's name and phone are not ours to keep.
        if (copy["offers"] is JsonObject offers)
        {
            offers.Remove("seller");
        }

        return copy.ToJsonString(Readable);
    }
}
