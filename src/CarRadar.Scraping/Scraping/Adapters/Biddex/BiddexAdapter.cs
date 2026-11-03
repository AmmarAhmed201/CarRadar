using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CarRadar.Scraping.Http;
using CarRadar.Sources;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Volo.Abp.DependencyInjection;

namespace CarRadar.Scraping.Adapters.Biddex;

/// <summary>
/// Walks biddex.com/ar/cars/used?page=N for ad links, then reads each ad's page for its JSON-LD.
/// About 12 ads per result page, so a full run is roughly (ads / 12) + ads requests at 2–5 s each.
/// </summary>
// ABP only exposes interfaces named after the class by default; the runner asks for every IListingSourceAdapter.
[ExposeServices(typeof(IListingSourceAdapter), typeof(BiddexAdapter))]
public class BiddexAdapter : ListingSiteAdapter, ITransientDependency
{
    private readonly IPoliteHttpClient _http;

    public BiddexAdapter(IPoliteHttpClient http, ILogger<BiddexAdapter>? logger = null)
        : base(logger ?? NullLogger<BiddexAdapter>.Instance)
    {
        _http = http;
    }

    public override string SourceName => SourceNames.Biddex;

    internal static Uri PageUri(Uri baseUri, int page) => WithPageQuery(baseUri, page);

    protected override Uri BuildPageUri(Uri baseUri, int page) => PageUri(baseUri, page);

    protected override Task<string> FetchAsync(Uri uri, CancellationToken cancellationToken) =>
        _http.GetStringAsync(uri, cancellationToken);

    protected override IReadOnlyList<ListEntry> ParseListPage(string html, Uri pageUri) =>
        BiddexParser.ParseListPage(html, pageUri).Select(u => new ListEntry(u)).ToList();

    protected override RawListing? ParseDetailPage(string html, Uri adUri) =>
        BiddexParser.ParseDetailPage(html, adUri);
}
