using System;

namespace CarRadar.Scraping.Http;

/// <summary>Bound from "Scraping:Http". The defaults are the polite ones; tests shrink the delays.</summary>
public class ScrapingHttpOptions
{
    public const string SectionName = "Scraping:Http";
    public const string HttpClientName = "CarRadar.Scraping";

    /// <summary>
    /// Sent with every request so site owners can see who we are. Put a way to reach you in it
    /// (a URL or an e-mail address) before running against real sites.
    /// </summary>
    public string UserAgent { get; set; } = "CarRadarBot/1.0 (personal used-car price tracker; one request every few seconds, once a day)";

    /// <summary>The token matched against "User-agent:" lines in robots.txt.</summary>
    public string RobotsToken { get; set; } = "CarRadarBot";

    /// <summary>Each request to a host waits a random time between these two after the previous one.</summary>
    public TimeSpan MinDelay { get; set; } = TimeSpan.FromSeconds(2);
    public TimeSpan MaxDelay { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>Retries for timeouts, network errors, 5xx and 429. 401/403 are never retried.</summary>
    public int MaxRetries { get; set; } = 3;

    /// <summary>First back-off for a retry; it doubles each time, with jitter.</summary>
    public TimeSpan RetryBaseDelay { get; set; } = TimeSpan.FromSeconds(15);

    /// <summary>A 429/503 asking us to wait longer than this ends the run as Blocked instead of waiting.</summary>
    public TimeSpan MaxRetryAfter { get; set; } = TimeSpan.FromMinutes(5);

    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>Page load limit for the headless browser, which also waits for the page's own data requests.</summary>
    public TimeSpan HeadlessTimeout { get; set; } = TimeSpan.FromSeconds(60);

    public TimeSpan RobotsCacheDuration { get; set; } = TimeSpan.FromHours(12);

    public long MaxResponseBytes { get; set; } = 8 * 1024 * 1024;
}
