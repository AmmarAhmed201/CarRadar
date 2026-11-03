using System;
using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Playwright;
using Volo.Abp.DependencyInjection;

namespace CarRadar.Scraping.Http;

public interface IHeadlessPageFetcher
{
    /// <summary>
    /// Loads a page in headless Chromium and returns the rendered HTML. Same rules as <see cref="IPoliteHttpClient"/>:
    /// robots.txt (read with the browser too), the honest User-Agent and the shared per-host spacing. A bot check or
    /// login wall ends the run as Blocked; it is never worked around.
    /// </summary>
    /// <exception cref="RobotsDisallowedException">robots.txt does not allow the URL.</exception>
    /// <exception cref="SourceBlockedException">401/403/429/503, a bot-check page, or robots.txt refused.</exception>
    /// <exception cref="PageNotFoundException">404/410.</exception>
    Task<string> GetHtmlAsync(Uri uri, CancellationToken cancellationToken = default);
}

public class HeadlessPageFetcher : IHeadlessPageFetcher, ISingletonDependency, IAsyncDisposable
{
    private readonly IPoliteHttpClient _polite;
    private readonly ScrapingHttpOptions _options;
    private readonly ILogger<HeadlessPageFetcher> _logger;
    private readonly SemaphoreSlim _startLock = new(1, 1);
    private readonly ConcurrentDictionary<string, (RobotsTxt Robots, DateTimeOffset ExpiresAt)> _robots = new(StringComparer.OrdinalIgnoreCase);
    private IPlaywright? _playwright;
    private IBrowser? _browser;

    public HeadlessPageFetcher(IPoliteHttpClient polite, IOptions<ScrapingHttpOptions> options, ILogger<HeadlessPageFetcher>? logger = null)
    {
        _polite = polite;
        _options = options.Value;
        _logger = logger ?? NullLogger<HeadlessPageFetcher>.Instance;
    }

    public async Task<string> GetHtmlAsync(Uri uri, CancellationToken cancellationToken = default)
    {
        var robots = await GetRobotsAsync(uri, cancellationToken);
        robots.EnsureAllowed(uri);

        var (status, title, html) = await LoadAsync(uri, robots.CrawlDelay, cancellationToken);

        if (status is 404 or 410)
        {
            throw new PageNotFoundException(uri, status);
        }

        var block = BlockDetector.Describe(uri, status, title, html);
        if (block != null)
        {
            throw new SourceBlockedException(block);
        }

        if (status >= 400)
        {
            throw new System.Net.Http.HttpRequestException($"HTTP {status} for {uri}");
        }

        return html;
    }

    /// <summary>robots.txt read in the browser as well, so the rules come from the same client that fetches the pages.</summary>
    private async Task<RobotsTxt> GetRobotsAsync(Uri uri, CancellationToken cancellationToken)
    {
        var key = uri.GetLeftPart(UriPartial.Authority);
        if (_robots.TryGetValue(key, out var cached) && cached.ExpiresAt > DateTimeOffset.UtcNow)
        {
            return cached.Robots;
        }

        RobotsTxt robots;
        try
        {
            var (status, _, body) = await LoadAsync(new Uri(key + "/robots.txt"), null, cancellationToken, asText: true);
            robots = RobotsTxt.FromResponse(uri.Host, status, body, _options.RobotsToken);
        }
        catch (PlaywrightException ex)
        {
            _logger.LogWarning(ex, "Could not read robots.txt for {Host} in the browser", uri.Host);
            robots = RobotsTxt.Unreadable($"robots.txt of {uri.Host} could not be read ({ex.Message}), so nothing there is fetched.");
        }

        var cacheFor = robots.UnreadableReason == null ? _options.RobotsCacheDuration : TimeSpan.FromMinutes(10);
        _robots[key] = (robots, DateTimeOffset.UtcNow + cacheFor);
        return robots;
    }

    private Task<(int Status, string Title, string Content)> LoadAsync(Uri uri, TimeSpan? crawlDelay, CancellationToken cancellationToken, bool asText = false) =>
        _polite.RunInSlotAsync(uri.Host, crawlDelay, async token =>
        {
            var browser = await GetBrowserAsync();

            // A fresh context per page: no cookies or storage carried between requests, like a first visit.
            await using var context = await browser.NewContextAsync(new BrowserNewContextOptions
            {
                UserAgent = _options.UserAgent,
                Locale = "en-US"
            });
            var page = await context.NewPageAsync();

            // Images, fonts and media are not needed to read the data; skipping them keeps the load on the site low.
            await page.RouteAsync("**/*", route =>
                route.Request.ResourceType is "image" or "media" or "font" ? route.AbortAsync() : route.ContinueAsync());

            token.ThrowIfCancellationRequested();
            IResponse? response;
            try
            {
                // The load event, not "network idle": these sites keep polling analytics forever, and the data we
                // read is in the server-rendered page.
                response = await page.GotoAsync(uri.AbsoluteUri, new PageGotoOptions
                {
                    WaitUntil = WaitUntilState.Load,
                    Timeout = (float)_options.HeadlessTimeout.TotalMilliseconds
                });
            }
            catch (TimeoutException ex)
            {
                // Playwright's own message is a page-long call log; the run log only needs the gist.
                throw new TimeoutException($"No page from {uri.Host} within {_options.HeadlessTimeout.TotalSeconds:0} s.", ex);
            }

            var status = response?.Status ?? 0;
            var title = await page.TitleAsync();
            var content = asText && response != null ? await response.TextAsync() : await page.ContentAsync();
            _logger.LogDebug("Headless GET {Url} -> {Status} '{Title}'", uri, status, title);
            return (status, title, content);
        }, cancellationToken);

    private async Task<IBrowser> GetBrowserAsync()
    {
        if (_browser != null)
        {
            return _browser;
        }

        await _startLock.WaitAsync();
        try
        {
            if (_browser == null)
            {
                _playwright = await Playwright.CreateAsync();
                _browser = await _playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true });
            }

            return _browser;
        }
        catch (PlaywrightException ex)
        {
            throw new InvalidOperationException(
                "Headless Chromium is not installed. Run 'playwright.ps1 install chromium' (or use the Playwright Docker image).", ex);
        }
        finally
        {
            _startLock.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_browser != null)
        {
            await _browser.CloseAsync();
        }

        _playwright?.Dispose();
        GC.SuppressFinalize(this);
    }
}

/// <summary>Recognises "you look like a bot" answers so they are reported as Blocked, not as empty results.</summary>
public static partial class BlockDetector
{
    /// <returns>Why the page is a block, or null when it looks like the real page.</returns>
    public static string? Describe(Uri uri, int status, string? title, string? html)
    {
        if (status is 401 or 403 or 429 or 503)
        {
            return $"{uri.Host} answered HTTP {status}{TitleSuffix(title)} to the headless browser; not bypassed.";
        }

        if (!string.IsNullOrEmpty(title) && ChallengeTitle().IsMatch(title))
        {
            return $"{uri.Host} showed a bot check{TitleSuffix(title)}; not bypassed.";
        }

        if (!string.IsNullOrEmpty(html) && ChallengeMarkup().IsMatch(html) && html.Length < 300_000 && !html.Contains("ld+json", StringComparison.Ordinal))
        {
            return $"{uri.Host} showed a CAPTCHA or bot check; not bypassed.";
        }

        return null;
    }

    private static string TitleSuffix(string? title) => string.IsNullOrWhiteSpace(title) ? "" : $" ('{title.Trim()}')";

    [GeneratedRegex(@"security check|just a moment|attention required|access denied|are you a robot|verify you are human|captcha|تحقق", RegexOptions.IgnoreCase)]
    private static partial Regex ChallengeTitle();

    [GeneratedRegex(@"cf-chl|challenge-platform|g-recaptcha|h-captcha|px-captcha|captcha-delivery|/captchaChallenge", RegexOptions.IgnoreCase)]
    private static partial Regex ChallengeMarkup();
}
