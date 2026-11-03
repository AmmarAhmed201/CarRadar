using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using AngleSharp.Html.Parser;

namespace CarRadar.Scraping.Adapters.CarSemsar;

/// <summary>
/// Reads CarSemsar pages. Search pages (/en/egypt/search?page=N, most recently updated first) list ads in
/// div.listing-car blocks; each ad page (/en/egypt/listing/{slug}-{id}) has label/value pairs
/// (.field-label / .field-value) and the title in h1.post-title. There is no JSON-LD.
/// Prices shown next to links (the homepage, the cards) are not used: only the ad page's "Asking Price".
/// </summary>
public static partial class CarSemsarParser
{
    private static readonly HtmlParser HtmlParser = new();

    public static IReadOnlyList<Uri> ParseSearchPage(string html, Uri pageUri)
    {
        var document = HtmlParser.ParseDocument(html);
        var links = new List<Uri>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var anchor in document.QuerySelectorAll("div.listing-car a[href]").OfType<IHtmlAnchorElement>())
        {
            var href = anchor.GetAttribute("href");
            if (href == null || !Uri.TryCreate(pageUri, href, out var uri) || ExternalIdFromUrl(uri) == null)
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

    /// <summary>The long number at the end of the slug: /en/egypt/listing/2015-toyota-camry-gl-8317916191417928.</summary>
    public static string? ExternalIdFromUrl(Uri uri)
    {
        if (!uri.Host.EndsWith("carsemsar.com", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var match = AdPath().Match(uri.AbsolutePath);
        return match.Success ? match.Groups["id"].Value : null;
    }

    public static RawListing? ParseListingPage(string html, Uri pageUri)
    {
        var document = HtmlParser.ParseDocument(html);
        var title = document.QuerySelector("h1.post-title")?.TextContent.Trim();
        var fields = Fields(document);
        if (string.IsNullOrEmpty(title) && fields.Count == 0)
        {
            return null;
        }

        string? Field(string label) => fields.TryGetValue(label, out var value) ? value : null;

        return new RawListing
        {
            ExternalId = ExternalIdFromUrl(pageUri),
            SourceUrl = pageUri.AbsoluteUri,
            // "2015 Toyota Camry GL": the normalizer takes the year, make and model from the title.
            Title = title,
            PriceText = Field("Asking Price"),
            KilometersText = Field("Mileage"),
            TransmissionText = Field("Transmission"),
            FuelTypeText = Field("Fuel Type"),
            BodyType = Field("Body Style"),
            Color = Field("Exterior Color") ?? Field("Color"),
            // "Seller: Private"; the "Dealer" box holds "Private Seller" or the showroom's name.
            SellerTypeText = Field("Seller") ?? Field("Dealer"),
            LocationText = Field("Location"),
            ImageUrl = document.QuerySelector("meta[property='og:image']")?.GetAttribute("content"),
            RawJson = JsonSerializer.Serialize(new { title, fields },
                new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping })
        };
    }

    /// <summary>Every label with its value, first occurrence wins. Contact numbers are left out.</summary>
    private static Dictionary<string, string> Fields(IDocument document)
    {
        var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var label in document.QuerySelectorAll(".field-label"))
        {
            var name = Collapse(label.TextContent);
            var value = label.NextElementSibling is { } sibling && sibling.ClassList.Contains("field-value")
                ? Collapse(sibling.TextContent)
                : null;
            if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(value) || name.Contains("Contact", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            fields.TryAdd(name, value);
        }

        return fields;
    }

    private static string Collapse(string text) => Whitespace().Replace(text, " ").Trim();

    [GeneratedRegex(@"^/(?:en|ar)/[a-z-]+/listing/[^/]*?-(?<id>\d{6,})/?$", RegexOptions.IgnoreCase)]
    private static partial Regex AdPath();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
