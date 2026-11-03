using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CarRadar.Scraping.Http;

namespace CarRadar.Adapters;

/// <summary>A site in memory: each URL returns a page or throws. Stands in for both the HTTP client and the headless browser.</summary>
internal sealed class FakeSite : IPoliteHttpClient, IHeadlessPageFetcher
{
    public Dictionary<string, Func<string>> Pages { get; } = new();
    public List<string> Requested { get; } = new();

    public Task<string> GetStringAsync(Uri uri, CancellationToken cancellationToken = default)
    {
        Requested.Add(uri.AbsoluteUri);
        return Pages.TryGetValue(uri.AbsoluteUri, out var page)
            ? Task.FromResult(page())
            : throw new InvalidOperationException($"Unexpected request to {uri}");
    }

    public Task<string> GetHtmlAsync(Uri uri, CancellationToken cancellationToken = default) => GetStringAsync(uri, cancellationToken);

    public Task<T> RunInSlotAsync<T>(string host, TimeSpan? crawlDelay, Func<CancellationToken, Task<T>> request, CancellationToken cancellationToken = default) =>
        request(cancellationToken);
}
