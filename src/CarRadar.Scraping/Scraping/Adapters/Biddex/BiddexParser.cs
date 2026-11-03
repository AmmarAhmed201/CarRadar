using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using AngleSharp.Html.Dom;
using AngleSharp.Html.Parser;
using CarRadar.Scraping.Parsing;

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
        var car = SchemaOrgCar.FindCar(SchemaOrgCar.JsonLdNodes(html));
        if (car == null)
        {
            return null;
        }

        var raw = SchemaOrgCar.ToRawListing(car, pageUri.AbsoluteUri, ExternalIdFromUrl(pageUri));
        return raw with
        {
            Title = Title(raw.Title),
            Trim = SchemaOrgCar.Property(car, "Classification"),
            SellerTypeText = SchemaOrgCar.Property(car, "Listing Source") ?? raw.SellerTypeText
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

    [GeneratedRegex(@"^/(?:(?:ar|en)/)?product/(?<slug>[^/]*?-(?<id>\d+))/details/?$", RegexOptions.IgnoreCase)]
    private static partial Regex AdPath();
}
