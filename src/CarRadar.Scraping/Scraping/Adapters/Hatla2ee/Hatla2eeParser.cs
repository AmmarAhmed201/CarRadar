using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using CarRadar.Scraping.Parsing;

namespace CarRadar.Scraping.Adapters.Hatla2ee;

/// <summary>
/// Reads Hatla2ee result pages (/en/car, /en/car/page/N). The cards are built from objects in the Next.js
/// flight payload: { href, title, properties[year, km, transmission, fuel], price, listingChips[location, make,
/// model], item{city, neighborhood, body_type, color, vehicle_type} }. The ad pages repeat the same data,
/// so they are not opened: one request per 26 ads instead of 27.
/// </summary>
public static partial class Hatla2eeParser
{
    private const string Host = "https://eg.hatla2ee.com";

    public static IReadOnlyList<RawListing> ParseResultPage(string html, Uri pageUri)
    {
        var payload = NextFlightPayload.Extract(html);
        var language = LanguagePrefix().Match(pageUri.AbsolutePath) is { Success: true } m ? m.Value.TrimEnd('/') : "/en";

        var listings = new List<RawListing>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var card in NextFlightPayload.FindObjects(payload, "\"hrefTitle\":"))
        {
            var listing = ToRawListing(card, language);
            if (listing != null && seen.Add(listing.SourceUrl))
            {
                listings.Add(listing);
            }
        }

        return listings;
    }

    private static RawListing? ToRawListing(JsonObject card, string language)
    {
        var href = Json.Text(card["href"]);
        if (href == null || !AdPath().IsMatch(href))
        {
            return null;
        }

        var item = card["item"] as JsonObject;
        // Rentals and new-car offers share the grid on some pages; only used cars for sale are wanted.
        var vehicleType = Json.Text(item?["vehicle_type"]);
        if (vehicleType != null && vehicleType != "used_car")
        {
            return null;
        }

        var properties = (card["properties"] as JsonArray)?.OfType<JsonObject>().ToList() ?? new();
        JsonObject? Property(string slug) => properties.FirstOrDefault(p => Json.Text(p["slug"]) == slug);
        // label_l1 is the Arabic label: Hatla2ee's English "Gas" means petrol (بنزين), which the English word would get wrong.
        string? Label(JsonObject? p) => Json.Text(p?["label_l1"]) ?? Json.Text(p?["label"]);

        var chips = (card["listingChips"] as JsonArray)?.OfType<JsonObject>().ToList() ?? new();
        var location = chips.FirstOrDefault(c => Json.Text(c["icon"]) == "location-icon");
        var make = chips.FirstOrDefault(c => Json.Text(c["href"]) is { } h && MakePath().IsMatch(h));
        var model = chips.FirstOrDefault(c => Json.Text(c["href"]) is { } h && ModelPath().IsMatch(h));

        var km = Json.Text(Property("km")?["label"]);
        // A price with a suffix ("/ day", "/ month") is a rent or an instalment, not the car's price.
        var hasSuffix = Json.Text(card["priceSuffix"]) != null;

        return new RawListing
        {
            ExternalId = Json.Text(card["id"]),
            SourceUrl = Host + language + href,
            Title = Json.Text(card["title"]),
            Make = Json.Text(make?["label"]),
            Model = Json.Text(model?["label"]),
            YearText = Json.Text(Property("year")?["label"]),
            KilometersText = km == null ? null : km + " km",
            TransmissionText = Label(Property("transmission")),
            FuelTypeText = Label(Property("fuel")),
            PriceValue = hasSuffix ? null : Json.Number(card["price"]),
            PriceCurrency = hasSuffix || card["price"] == null ? null : "EGP",
            BodyType = Json.Text(item?["body_type"]),
            Color = Json.Text(item?["color"]),
            GovernorateText = Json.Text(item?["city"]),
            CityText = Json.Text(item?["neighborhood"]),
            LocationText = Json.Text(location?["label"]),
            SellerTypeText = Json.Text(card["dealerTag"]) != null ? "dealer" : null,
            ImageUrl = (card["images"] as JsonArray)?.Select(Json.Text).FirstOrDefault(u => u != null),
            RawJson = Json.Compact(card, "images", "contact_details", "contactInfo", "ctaMetrics", "className", "badges")
        };
    }

    [GeneratedRegex(@"^/(ar|en)/")]
    private static partial Regex LanguagePrefix();

    [GeneratedRegex(@"^/car/(?!city/)[a-z0-9-]+/[a-z0-9-]+/\d+$")]
    private static partial Regex AdPath();

    [GeneratedRegex(@"^/car/(?!city$|city/)[a-z0-9-]+$")]
    private static partial Regex MakePath();

    [GeneratedRegex(@"^/car/(?!city/)[a-z0-9-]+/[a-z0-9-]+$")]
    private static partial Regex ModelPath();
}
