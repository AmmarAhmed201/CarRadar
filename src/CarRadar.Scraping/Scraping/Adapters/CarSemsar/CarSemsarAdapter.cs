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

namespace CarRadar.Scraping.Adapters.CarSemsar;

/// <summary>
/// Walks carsemsar.com/en/egypt/search?page=N (20 ads per page, about 18 pages) and opens every /listing/ page
/// for its data. The source's base URL is the site root for the country (…/en/egypt); search lives under it.
/// </summary>
[ExposeServices(typeof(IListingSourceAdapter), typeof(CarSemsarAdapter))]
public class CarSemsarAdapter : ListingSiteAdapter, ITransientDependency
{
    private readonly IPoliteHttpClient _http;

    public CarSemsarAdapter(IPoliteHttpClient http, ILogger<CarSemsarAdapter>? logger = null)
        : base(logger ?? NullLogger<CarSemsarAdapter>.Instance)
    {
        _http = http;
    }

    public override string SourceName => SourceNames.CarSemsar;

    internal static Uri PageUri(Uri baseUri, int page)
    {
        var search = new Uri(baseUri.AbsoluteUri.TrimEnd('/') + "/search");
        return new UriBuilder(search) { Query = $"page={Math.Max(page, 1)}" }.Uri;
    }

    protected override Uri BuildPageUri(Uri baseUri, int page) => PageUri(baseUri, page);

    protected override Task<string> FetchAsync(Uri uri, CancellationToken cancellationToken) =>
        _http.GetStringAsync(uri, cancellationToken);

    protected override IReadOnlyList<ListEntry> ParseListPage(string html, Uri pageUri) =>
        CarSemsarParser.ParseSearchPage(html, pageUri).Select(u => new ListEntry(u)).ToList();

    protected override RawListing? ParseDetailPage(string html, Uri adUri) =>
        CarSemsarParser.ParseListingPage(html, adUri);
}
