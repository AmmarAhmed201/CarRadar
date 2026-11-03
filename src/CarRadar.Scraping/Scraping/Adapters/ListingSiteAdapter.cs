using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using CarRadar.Scraping.Http;
using Microsoft.Extensions.Logging;

namespace CarRadar.Scraping.Adapters;

/// <summary>One ad on a result page: complete when the page already holds its data, otherwise just its link.</summary>
public sealed record ListEntry(Uri Url, RawListing? Listing = null);

/// <summary>
/// The walk every site shares: result pages 1..MaxPages, stop when a page brings no ad we have not seen
/// (past the end, or a site that repeats its last page), read each ad's own page when the result page is not
/// enough. A refusal part-way keeps what was read; a refusal on page 1 fails the run.
/// </summary>
public abstract class ListingSiteAdapter : IListingSourceAdapter
{
    protected ListingSiteAdapter(ILogger logger)
    {
        Logger = logger;
    }

    protected ILogger Logger { get; }

    public abstract string SourceName { get; }

    protected abstract Uri BuildPageUri(Uri baseUri, int page);

    /// <summary>GETs a page (plain HTTP or the headless browser), with the polite rules applied.</summary>
    protected abstract Task<string> FetchAsync(Uri uri, CancellationToken cancellationToken);

    /// <summary>The ads on a result page, in page order. Empty past the last page.</summary>
    protected abstract IReadOnlyList<ListEntry> ParseListPage(string html, Uri pageUri);

    /// <summary>For entries without data: the ad as its own page describes it, or null if the page has none.</summary>
    protected virtual RawListing? ParseDetailPage(string html, Uri adUri) => null;

    public async Task<IReadOnlyList<RawListing>> FetchAsync(SourceOptions options, CancellationToken cancellationToken)
    {
        var baseUri = new Uri(options.BaseUrl);
        var progress = options.Progress;
        var results = new List<RawListing>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        for (var page = 1; page <= options.MaxPages; page++)
        {
            var pageUri = BuildPageUri(baseUri, page);
            string html;
            try
            {
                html = await FetchAsync(pageUri, cancellationToken);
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

            var entries = ParseListPage(html, pageUri);
            var fresh = entries.Where(e => seen.Add(e.Url.AbsoluteUri)).ToList();
            if (fresh.Count == 0)
            {
                progress.ReachedEnd = true;
                Logger.LogInformation("{Source}: reached the end at page {Page} ({Count} ads)", SourceName, page, seen.Count);
                return results;
            }

            foreach (var entry in fresh)
            {
                if (entry.Listing != null)
                {
                    results.Add(entry.Listing);
                }
                else if (!await ReadAdAsync(entry.Url, progress, results, cancellationToken))
                {
                    return results;
                }
            }
        }

        Logger.LogWarning("{Source}: stopped at MaxPages ({MaxPages}) before the last page", SourceName, options.MaxPages);
        return results;
    }

    /// <returns>False when the site started refusing us and the run should stop.</returns>
    private async Task<bool> ReadAdAsync(Uri link, ScrapeProgress progress, List<RawListing> results, CancellationToken cancellationToken)
    {
        try
        {
            var html = await FetchAsync(link, cancellationToken);
            progress.PagesFetched++;

            var raw = ParseDetailPage(html, link);
            if (raw == null)
            {
                progress.AddPageError(link.AbsoluteUri, "the ad page has no readable car data; its layout may have changed");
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

    /// <summary>?page=N on the base URL (page 1 is the base URL itself).</summary>
    protected static Uri WithPageQuery(Uri baseUri, int page, string parameter = "page")
    {
        if (page <= 1)
        {
            return baseUri;
        }

        var query = System.Web.HttpUtility.ParseQueryString(baseUri.Query);
        query[parameter] = page.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return new UriBuilder(baseUri) { Query = query.ToString() }.Uri;
    }
}
