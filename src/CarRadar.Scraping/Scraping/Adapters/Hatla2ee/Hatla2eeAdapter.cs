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

namespace CarRadar.Scraping.Adapters.Hatla2ee;

/// <summary>
/// Walks eg.hatla2ee.com/en/car/page/N in the headless browser: the site answers .NET's HTTP client with 403
/// (even for robots.txt) but serves the browser, with the same honest User-Agent. Around 26 ads per page and
/// 700+ pages: a complete run takes about an hour, so the source needs MaxPages of 800 or more to count removals.
/// </summary>
[ExposeServices(typeof(IListingSourceAdapter), typeof(Hatla2eeAdapter))]
public class Hatla2eeAdapter : ListingSiteAdapter, ITransientDependency
{
    private readonly IHeadlessPageFetcher _browser;

    public Hatla2eeAdapter(IHeadlessPageFetcher browser, ILogger<Hatla2eeAdapter>? logger = null)
        : base(logger ?? NullLogger<Hatla2eeAdapter>.Instance)
    {
        _browser = browser;
    }

    public override string SourceName => SourceNames.Hatla2ee;

    internal static Uri PageUri(Uri baseUri, int page) =>
        page <= 1 ? baseUri : new Uri(baseUri.AbsoluteUri.TrimEnd('/') + "/page/" + page);

    protected override Uri BuildPageUri(Uri baseUri, int page) => PageUri(baseUri, page);

    protected override Task<string> FetchAsync(Uri uri, CancellationToken cancellationToken) =>
        _browser.GetHtmlAsync(uri, cancellationToken);

    protected override IReadOnlyList<ListEntry> ParseListPage(string html, Uri pageUri) =>
        Hatla2eeParser.ParseResultPage(html, pageUri).Select(l => new ListEntry(new Uri(l.SourceUrl), l)).ToList();
}
