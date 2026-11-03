using System;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Polly;
using Polly.Retry;
using Volo.Abp.DependencyInjection;

namespace CarRadar.Scraping.Http;

public interface IPoliteHttpClient
{
    /// <summary>
    /// GETs a page the polite way: robots.txt is checked, requests to one host are spaced 2–5 s apart (or the
    /// site's Crawl-delay), and failures back off.
    /// </summary>
    /// <exception cref="RobotsDisallowedException">robots.txt does not allow the URL.</exception>
    /// <exception cref="SourceBlockedException">401/403, or 429/503 that did not clear.</exception>
    /// <exception cref="PageNotFoundException">404/410.</exception>
    /// <exception cref="HttpRequestException">Anything else that still failed after the retries.</exception>
    Task<string> GetStringAsync(Uri uri, CancellationToken cancellationToken = default);
}

public class PoliteHttpClient : IPoliteHttpClient, ISingletonDependency
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ScrapingHttpOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<PoliteHttpClient> _logger;
    private readonly ResiliencePipeline<HttpResponseMessage> _pipeline;
    private readonly ConcurrentDictionary<string, HostSlot> _hosts = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, (RobotsTxt Robots, DateTimeOffset ExpiresAt)> _robots = new(StringComparer.OrdinalIgnoreCase);

    public PoliteHttpClient(
        IHttpClientFactory httpClientFactory,
        IOptions<ScrapingHttpOptions> options,
        TimeProvider? timeProvider = null,
        ILogger<PoliteHttpClient>? logger = null)
    {
        _httpClientFactory = httpClientFactory;
        _options = options.Value;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _logger = logger ?? NullLogger<PoliteHttpClient>.Instance;
        _pipeline = BuildPipeline();
    }

    public async Task<string> GetStringAsync(Uri uri, CancellationToken cancellationToken = default)
    {
        var robots = await GetRobotsAsync(uri, cancellationToken);
        if (!robots.IsAllowed(uri))
        {
            throw new RobotsDisallowedException(uri);
        }

        using var response = await SendAsync(uri, robots.CrawlDelay, cancellationToken);
        var status = (int)response.StatusCode;

        if (response.IsSuccessStatusCode)
        {
            return await response.Content.ReadAsStringAsync(cancellationToken);
        }

        throw status switch
        {
            401 or 403 => new SourceBlockedException($"{uri.Host} answered HTTP {status} (access refused) for {uri}."),
            429 or 503 => new SourceBlockedException($"{uri.Host} kept answering HTTP {status} (slow down) for {uri}; stopped instead of pushing on."),
            404 or 410 => new PageNotFoundException(uri, status),
            _ => new HttpRequestException($"HTTP {status} for {uri}", null, response.StatusCode)
        };
    }

    private async Task<HttpResponseMessage> SendAsync(Uri uri, TimeSpan? crawlDelay, CancellationToken cancellationToken)
    {
        var client = _httpClientFactory.CreateClient(ScrapingHttpOptions.HttpClientName);
        var slot = _hosts.GetOrAdd(uri.Host, _ => new HostSlot());

        return await _pipeline.ExecuteAsync(async token =>
        {
            // One request at a time per host, spaced by the polite delay. Retries queue up behind it too.
            await slot.Lock.WaitAsync(token);
            try
            {
                var wait = slot.NextAllowedAt - _timeProvider.GetUtcNow();
                if (wait > TimeSpan.Zero)
                {
                    await Task.Delay(wait, _timeProvider, token);
                }

                using var request = new HttpRequestMessage(HttpMethod.Get, uri);
                request.Headers.UserAgent.ParseAdd(_options.UserAgent);
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/html"));
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("*/*", 0.8));
                request.Headers.AcceptLanguage.ParseAdd("ar,en;q=0.8");

                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
                timeout.CancelAfter(_options.Timeout);
                try
                {
                    var response = await client.SendAsync(request, HttpCompletionOption.ResponseContentRead, timeout.Token);
                    _logger.LogDebug("GET {Url} -> {Status}", uri, (int)response.StatusCode);
                    return response;
                }
                catch (OperationCanceledException) when (!token.IsCancellationRequested)
                {
                    throw new TimeoutException($"No answer from {uri.Host} within {_options.Timeout.TotalSeconds:0} s.");
                }
                finally
                {
                    slot.NextAllowedAt = _timeProvider.GetUtcNow() + NextDelay(crawlDelay);
                }
            }
            finally
            {
                slot.Lock.Release();
            }
        }, cancellationToken);
    }

    private TimeSpan NextDelay(TimeSpan? crawlDelay)
    {
        var min = _options.MinDelay;
        var max = _options.MaxDelay < min ? min : _options.MaxDelay;
        var delay = min + TimeSpan.FromMilliseconds(Random.Shared.NextDouble() * (max - min).TotalMilliseconds);
        return crawlDelay > delay ? crawlDelay.Value : delay;
    }

    private async Task<RobotsTxt> GetRobotsAsync(Uri uri, CancellationToken cancellationToken)
    {
        var key = uri.GetLeftPart(UriPartial.Authority);
        if (_robots.TryGetValue(key, out var cached) && cached.ExpiresAt > _timeProvider.GetUtcNow())
        {
            return cached.Robots;
        }

        RobotsTxt robots;
        var cacheFor = _options.RobotsCacheDuration;
        try
        {
            using var response = await SendAsync(new Uri(key + "/robots.txt"), null, cancellationToken);
            var status = (int)response.StatusCode;
            if (response.IsSuccessStatusCode)
            {
                robots = RobotsTxt.Parse(await response.Content.ReadAsStringAsync(cancellationToken), _options.RobotsToken);
            }
            else if (status is 401 or 403 || status >= 500)
            {
                // We could not learn the rules, so we assume everything is off limits (RFC 9309, 2.3.1.4).
                robots = RobotsTxt.DisallowAll;
                cacheFor = TimeSpan.FromMinutes(10);
            }
            else
            {
                // 404 and other 4xx: the site has no robots.txt, nothing is restricted.
                robots = RobotsTxt.AllowAll;
            }
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Could not read robots.txt for {Host}", uri.Host);
            robots = RobotsTxt.DisallowAll;
            cacheFor = TimeSpan.FromMinutes(10);
        }

        _robots[key] = (robots, _timeProvider.GetUtcNow() + cacheFor);
        return robots;
    }

    private ResiliencePipeline<HttpResponseMessage> BuildPipeline()
    {
        return new ResiliencePipelineBuilder<HttpResponseMessage> { TimeProvider = _timeProvider }
            .AddRetry(new RetryStrategyOptions<HttpResponseMessage>
            {
                MaxRetryAttempts = Math.Max(_options.MaxRetries, 1),
                ShouldHandle = args => ValueTask.FromResult(_options.MaxRetries > 0 && ShouldRetry(args.Outcome)),
                BackoffType = DelayBackoffType.Exponential,
                UseJitter = true,
                Delay = _options.RetryBaseDelay,
                DelayGenerator = args => ValueTask.FromResult(RetryAfter(args.Outcome.Result)),
                OnRetry = args =>
                {
                    _logger.LogInformation("Backing off {Delay} before retry {Attempt}: {Reason}", args.RetryDelay,
                        args.AttemptNumber + 1,
                        args.Outcome.Exception?.Message ?? $"HTTP {(int?)args.Outcome.Result?.StatusCode}");
                    args.Outcome.Result?.Dispose();
                    return ValueTask.CompletedTask;
                }
            })
            .Build();
    }

    private bool ShouldRetry(Outcome<HttpResponseMessage> outcome)
    {
        if (outcome.Exception is HttpRequestException or TimeoutException)
        {
            return true;
        }

        var response = outcome.Result;
        if (response == null)
        {
            return false;
        }

        var status = (int)response.StatusCode;
        if (status is 429 or 503)
        {
            // When the site names a wait we are not willing to make, stop here rather than retry early.
            var retryAfter = RetryAfter(response);
            return retryAfter == null || retryAfter <= _options.MaxRetryAfter;
        }

        return status >= 500;
    }

    /// <summary>The wait a 429/503 asks for in Retry-After, or null to use the exponential back-off.</summary>
    private TimeSpan? RetryAfter(HttpResponseMessage? response)
    {
        var header = response?.Headers.RetryAfter;
        if (header == null)
        {
            return null;
        }

        var wait = header.Delta ?? (header.Date.HasValue ? header.Date.Value - _timeProvider.GetUtcNow() : null);
        return wait < TimeSpan.Zero ? TimeSpan.Zero : wait;
    }

    private sealed class HostSlot
    {
        public SemaphoreSlim Lock { get; } = new(1, 1);
        public DateTimeOffset NextAllowedAt { get; set; } = DateTimeOffset.MinValue;
    }
}

public class RobotsDisallowedException : SourceBlockedException
{
    public RobotsDisallowedException(Uri uri)
        : base($"robots.txt of {uri.Host} does not allow {uri.PathAndQuery}.")
    {
        Uri = uri;
    }

    public Uri Uri { get; }
}

public class PageNotFoundException : Exception
{
    public PageNotFoundException(Uri uri, int statusCode)
        : base($"HTTP {statusCode}: the page is gone ({uri}).")
    {
        Uri = uri;
    }

    public Uri Uri { get; }
}
