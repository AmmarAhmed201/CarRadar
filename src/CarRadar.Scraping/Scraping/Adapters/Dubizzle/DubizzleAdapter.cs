using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using CarRadar.Scraping.Http;
using CarRadar.Scraping.Parsing;
using CarRadar.Sources;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Volo.Abp.DependencyInjection;

namespace CarRadar.Scraping.Adapters.Dubizzle;

/// <summary>
/// dubizzle.com.eg (formerly OLX Egypt). As of 2026-11-04 it answers both plain HTTP and the headless browser
/// with HTTP 503 "Security check", so every run ends as Blocked with that reason; the check is not worked around.
/// Should the site ever serve the page, the cars are read from its schema.org JSON-LD (ItemList or Car nodes);
/// that part has not been checked against a real page, so a run that finds nothing fails as "layout changed".
/// </summary>
[ExposeServices(typeof(IListingSourceAdapter), typeof(DubizzleAdapter))]
public class DubizzleAdapter : ListingSiteAdapter, ITransientDependency
{
    private readonly IHeadlessPageFetcher _browser;

    public DubizzleAdapter(IHeadlessPageFetcher browser, ILogger<DubizzleAdapter>? logger = null)
        : base(logger ?? NullLogger<DubizzleAdapter>.Instance)
    {
        _browser = browser;
    }

    public override string SourceName => SourceNames.Dubizzle;

    // robots.txt forbids search[…], sorting= and the like, so only the plain category page and ?page=N are used.
    protected override Uri BuildPageUri(Uri baseUri, int page) => WithPageQuery(baseUri, page);

    protected override Task<string> FetchAsync(Uri uri, CancellationToken cancellationToken) =>
        _browser.GetHtmlAsync(uri, cancellationToken);

    protected override IReadOnlyList<ListEntry> ParseListPage(string html, Uri pageUri)
    {
        var nodes = SchemaOrgCar.JsonLdNodes(html);
        var cars = nodes
            .Where(n => Json.HasType(n, "ItemList"))
            .SelectMany(l => (l["itemListElement"] as JsonArray)?.OfType<JsonObject>() ?? Enumerable.Empty<JsonObject>())
            .Select(e => e["item"] as JsonObject ?? e)
            .Concat(nodes)
            .Where(n => Json.HasType(n, "Car") || Json.HasType(n, "Vehicle"));

        var entries = new List<ListEntry>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var car in cars)
        {
            var url = Json.Text(car["url"]);
            if (url == null || !Uri.TryCreate(pageUri, url, out var adUri) || !adUri.Host.EndsWith("dubizzle.com.eg", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (seen.Add(adUri.AbsoluteUri))
            {
                entries.Add(new ListEntry(adUri, SchemaOrgCar.ToRawListing(car, adUri.AbsoluteUri, Json.Text(car["sku"]))));
            }
        }

        return entries;
    }
}
