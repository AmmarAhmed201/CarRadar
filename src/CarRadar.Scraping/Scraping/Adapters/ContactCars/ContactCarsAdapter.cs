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

namespace CarRadar.Scraping.Adapters.ContactCars;

/// <summary>
/// Walks contactcars.com/en/used-cars?page=N in the headless browser: the site answers .NET's HTTP client with
/// 403 but serves the browser (same honest User-Agent). robots.txt rules out /en/cars, /en/usedcars/ and
/// /cars/used/; this adapter only requests /en/used-cars.
/// </summary>
[ExposeServices(typeof(IListingSourceAdapter), typeof(ContactCarsAdapter))]
public class ContactCarsAdapter : ListingSiteAdapter, ITransientDependency
{
    private readonly IHeadlessPageFetcher _browser;

    public ContactCarsAdapter(IHeadlessPageFetcher browser, ILogger<ContactCarsAdapter>? logger = null)
        : base(logger ?? NullLogger<ContactCarsAdapter>.Instance)
    {
        _browser = browser;
    }

    public override string SourceName => SourceNames.ContactCars;

    protected override Uri BuildPageUri(Uri baseUri, int page) => WithPageQuery(baseUri, page);

    protected override Task<string> FetchAsync(Uri uri, CancellationToken cancellationToken) =>
        _browser.GetHtmlAsync(uri, cancellationToken);

    protected override IReadOnlyList<ListEntry> ParseListPage(string html, Uri pageUri) =>
        ContactCarsParser.ParseResultPage(html, pageUri).Select(l => new ListEntry(new Uri(l.SourceUrl), l)).ToList();
}
