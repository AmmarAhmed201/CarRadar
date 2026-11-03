using System;
using System.Collections.Generic;
using CarRadar.Sources;

namespace CarRadar.Scraping;

/// <summary>What an adapter needs for one run.</summary>
public class SourceOptions
{
    public required string SourceName { get; init; }
    public required string BaseUrl { get; init; }
    public SourceStrategy Strategy { get; init; }
    public int MaxPages { get; init; } = 20;

    /// <summary>Only ads at or under this price are wanted, when the site can filter by price. Null = no filter.</summary>
    public decimal? MaxPriceEgp { get; init; }

    /// <summary>Filled by the adapter as it works; read by the run orchestrator.</summary>
    public ScrapeProgress Progress { get; } = new();
}

public class ScrapeProgress
{
    public int PagesFetched { get; set; }

    /// <summary>
    /// True when the adapter walked every result page (no page failed and it was not cut by MaxPages).
    /// Only complete runs count toward marking unseen ads as Removed.
    /// </summary>
    public bool ReachedEnd { get; set; }

    public List<string> PageErrors { get; } = new();

    public void AddPageError(string url, Exception exception) =>
        PageErrors.Add($"{url}: {exception.GetType().Name}: {exception.Message}");
}
