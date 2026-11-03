using System;
using System.Collections.Generic;

namespace CarRadar.Scraping;

/// <summary>Bound from the "Scraping" section of appsettings.</summary>
public class ScrapingOptions
{
    public const string SectionName = "Scraping";

    /// <summary>
    /// Feature flag per adapter ("Biddex": true). An adapter that is missing here is switched off, so a new
    /// adapter never starts hitting a site until someone turns it on.
    /// </summary>
    public Dictionary<string, bool> Adapters { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>A run still marked Running after this long is treated as dead (the process stopped mid-run).</summary>
    public TimeSpan StaleRunAfter { get; set; } = TimeSpan.FromHours(6);

    public bool IsAdapterEnabled(string sourceName) =>
        Adapters.TryGetValue(sourceName, out var enabled) && enabled;
}
