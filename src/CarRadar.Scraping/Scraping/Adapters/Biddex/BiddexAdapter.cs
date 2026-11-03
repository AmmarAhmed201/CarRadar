using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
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
public class BiddexAdapter : IListingSourceAdapter, ITransientDependency
{
    private readonly IPoliteHttpClient _http;
    private readonly ILogger<BiddexAdapter> _logger;

    public BiddexAdapter(IPoliteHttpClient http, ILogger<BiddexAdapter>? logger = null)
    {
        _http = http;
        _logger = logger ?? NullLogger<BiddexAdapter>.Instance;
    }

    public string SourceName => SourceNames.Biddex;

    public async Task<IReadOnlyList<RawListing>> FetchAsync(SourceOptions options, CancellationToken cancellationToken)
    {
        var baseUri = new Uri(options.BaseUrl);
        var progress = options.Progress;
        var results = new List<RawListing>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        for (var page = 1; page <= options.MaxPages; page++)
        {
            var pageUri = PageUri(baseUri, page);
            string html;
            try
            {
                html = await _http.GetStringAsync(pageUri, cancellationToken);
            }
            catch (SourceBlockedException ex) when (page > 1)
            {
                progress.BlockedReason = ex.Message;
                return results;
            }
            catch (Exception ex) when (page > 1 && ex is HttpRequestException or TimeoutException or PageNotFoundException)
            {
                // Keep what we have; the run is not complete, so nothing is counted as missed.
                progress.AddPageError(pageUri.AbsoluteUri, ex);
                return results;
            }

            progress.PagesFetched++;

            var links = BiddexParser.ParseListPage(html, pageUri);
            var fresh = links.Where(l => seen.Add(l.AbsoluteUri)).ToList();
            if (fresh.Count == 0)
            {
                // Past the last page the grid is empty; a site that clamps the page number repeats the last one.
                progress.ReachedEnd = true;
                _logger.LogInformation("Biddex: reached the end at page {Page} ({Count} ads)", page, seen.Count);
                return results;
            }

            foreach (var link in fresh)
            {
                if (!await ReadAdAsync(link, progress, results, cancellationToken))
                {
                    return results;
                }
            }
        }

        _logger.LogWarning("Biddex: stopped at MaxPages ({MaxPages}) before the last page", options.MaxPages);
        return results;
    }

    /// <returns>False when the site started refusing us and the run should stop.</returns>
    private async Task<bool> ReadAdAsync(Uri link, ScrapeProgress progress, List<RawListing> results, CancellationToken cancellationToken)
    {
        try
        {
            var html = await _http.GetStringAsync(link, cancellationToken);
            progress.PagesFetched++;

            var raw = BiddexParser.ParseDetailPage(html, link);
            if (raw == null)
            {
                progress.AddPageError(link.AbsoluteUri, "the ad page has no Car data (JSON-LD); its layout may have changed");
                progress.UnreadListingUrls.Add(link.AbsoluteUri);
            }
            else
            {
                results.Add(raw);
            }
        }
        catch (PageNotFoundException)
        {
            // Sold or withdrawn between the result page and now: let it count as missed.
        }
        catch (RobotsDisallowedException ex)
        {
            progress.AddPageError(link.AbsoluteUri, ex.Message);
            progress.UnreadListingUrls.Add(link.AbsoluteUri);
        }
        catch (SourceBlockedException ex)
        {
            progress.BlockedReason = ex.Message;
            return false;
        }
        catch (Exception ex) when (ex is HttpRequestException or TimeoutException)
        {
            progress.AddPageError(link.AbsoluteUri, ex);
            progress.UnreadListingUrls.Add(link.AbsoluteUri);
        }

        return true;
    }

    internal static Uri PageUri(Uri baseUri, int page)
    {
        if (page <= 1)
        {
            return baseUri;
        }

        var query = System.Web.HttpUtility.ParseQueryString(baseUri.Query);
        query["page"] = page.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return new UriBuilder(baseUri) { Query = query.ToString() }.Uri;
    }
}
