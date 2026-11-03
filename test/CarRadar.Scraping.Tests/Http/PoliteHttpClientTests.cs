using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using CarRadar.Scraping;
using CarRadar.Scraping.Http;
using Microsoft.Extensions.Options;
using Shouldly;
using Xunit;

namespace CarRadar.Http;

public class PoliteHttpClientTests
{
    private static readonly Uri Page = new("https://cars.test/used");

    private readonly FakeHandler _handler = new();

    private PoliteHttpClient Client(Action<ScrapingHttpOptions>? configure = null)
    {
        var options = new ScrapingHttpOptions
        {
            UserAgent = "CarRadarBot/1.0 (test)",
            MinDelay = TimeSpan.Zero,
            MaxDelay = TimeSpan.Zero,
            RetryBaseDelay = TimeSpan.FromMilliseconds(1),
            Timeout = TimeSpan.FromSeconds(5)
        };
        configure?.Invoke(options);
        return new PoliteHttpClient(new FakeFactory(_handler), Options.Create(options));
    }

    [Fact]
    public async Task Sends_an_honest_user_agent_and_reads_robots_once()
    {
        _handler.Robots(HttpStatusCode.OK, "User-agent: *\nDisallow: /private");
        _handler.Respond(Page, HttpStatusCode.OK, "<html>ok</html>", times: 2);
        var client = Client();

        (await client.GetStringAsync(Page)).ShouldBe("<html>ok</html>");
        await client.GetStringAsync(Page);

        _handler.Requests.Count(r => r.Path == "/robots.txt").ShouldBe(1);
        _handler.Requests.ShouldAllBe(r => r.UserAgent == "CarRadarBot/1.0 (test)");
    }

    [Fact]
    public async Task A_url_robots_txt_disallows_is_never_requested()
    {
        _handler.Robots(HttpStatusCode.OK, "User-agent: *\nDisallow: /used");

        await Should.ThrowAsync<RobotsDisallowedException>(() => Client().GetStringAsync(Page));
        _handler.Requests.ShouldNotContain(r => r.Path == "/used");
    }

    [Fact]
    public async Task No_robots_txt_means_no_restrictions_but_an_unreadable_one_means_stay_out()
    {
        _handler.Robots(HttpStatusCode.NotFound, "");
        _handler.Respond(Page, HttpStatusCode.OK, "ok");
        (await Client().GetStringAsync(Page)).ShouldBe("ok");

        var other = new FakeHandler();
        other.Robots(HttpStatusCode.InternalServerError, "");
        other.Respond(Page, HttpStatusCode.OK, "ok");
        var client = new PoliteHttpClient(new FakeFactory(other), Options.Create(new ScrapingHttpOptions
        {
            MinDelay = TimeSpan.Zero, MaxDelay = TimeSpan.Zero, MaxRetries = 0
        }));
        var ex = await Should.ThrowAsync<SourceBlockedException>(() => client.GetStringAsync(Page));
        ex.Message.ShouldContain("refused to serve its robots.txt (HTTP 500)");
        other.Requests.ShouldNotContain(r => r.Path == "/used");
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.Unauthorized)]
    public async Task Access_refused_stops_without_retrying(HttpStatusCode status)
    {
        _handler.Robots(HttpStatusCode.NotFound, "");
        _handler.Respond(Page, status, "captcha");

        await Should.ThrowAsync<SourceBlockedException>(() => Client().GetStringAsync(Page));
        _handler.Requests.Count(r => r.Path == "/used").ShouldBe(1);
    }

    [Fact]
    public async Task Too_many_requests_waits_as_asked_then_continues()
    {
        _handler.Robots(HttpStatusCode.NotFound, "");
        _handler.Respond(Page, HttpStatusCode.TooManyRequests, "", retryAfterSeconds: 0);
        _handler.Respond(Page, HttpStatusCode.OK, "ok");

        (await Client().GetStringAsync(Page)).ShouldBe("ok");
        _handler.Requests.Count(r => r.Path == "/used").ShouldBe(2);
    }

    [Fact]
    public async Task A_long_retry_after_ends_the_run_instead_of_waiting()
    {
        _handler.Robots(HttpStatusCode.NotFound, "");
        _handler.Respond(Page, HttpStatusCode.TooManyRequests, "", retryAfterSeconds: 3600);

        var ex = await Should.ThrowAsync<SourceBlockedException>(() => Client().GetStringAsync(Page));
        ex.Message.ShouldContain("429");
        _handler.Requests.Count(r => r.Path == "/used").ShouldBe(1);
    }

    [Fact]
    public async Task Rate_limiting_that_never_clears_ends_as_blocked()
    {
        _handler.Robots(HttpStatusCode.NotFound, "");
        _handler.Respond(Page, HttpStatusCode.TooManyRequests, "", retryAfterSeconds: 0, times: 10);

        await Should.ThrowAsync<SourceBlockedException>(() => Client(o => o.MaxRetries = 2).GetStringAsync(Page));
        _handler.Requests.Count(r => r.Path == "/used").ShouldBe(3);
    }

    [Fact]
    public async Task Server_errors_are_retried_with_back_off()
    {
        _handler.Robots(HttpStatusCode.NotFound, "");
        _handler.Respond(Page, HttpStatusCode.BadGateway, "", times: 2);
        _handler.Respond(Page, HttpStatusCode.OK, "ok");

        (await Client().GetStringAsync(Page)).ShouldBe("ok");
        _handler.Requests.Count(r => r.Path == "/used").ShouldBe(3);
    }

    [Fact]
    public async Task A_missing_page_is_reported_as_gone()
    {
        _handler.Robots(HttpStatusCode.NotFound, "");
        _handler.Respond(Page, HttpStatusCode.NotFound, "");

        await Should.ThrowAsync<PageNotFoundException>(() => Client().GetStringAsync(Page));
        _handler.Requests.Count(r => r.Path == "/used").ShouldBe(1);
    }

    [Fact]
    public async Task Requests_to_one_host_are_spaced_out()
    {
        _handler.Robots(HttpStatusCode.NotFound, "");
        _handler.Respond(Page, HttpStatusCode.OK, "ok", times: 3);
        var client = Client(o =>
        {
            o.MinDelay = TimeSpan.FromMilliseconds(150);
            o.MaxDelay = TimeSpan.FromMilliseconds(200);
        });

        // robots.txt + 3 pages = 3 gaps of at least 150 ms, even when the calls are made at the same time.
        var watch = Stopwatch.StartNew();
        await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => client.GetStringAsync(Page)));
        watch.Elapsed.ShouldBeGreaterThanOrEqualTo(TimeSpan.FromMilliseconds(440));

        var times = _handler.Requests.Select(r => r.At).ToList();
        for (var i = 1; i < times.Count; i++)
        {
            (times[i] - times[i - 1]).ShouldBeGreaterThanOrEqualTo(TimeSpan.FromMilliseconds(140));
        }
    }

    private sealed class FakeFactory : IHttpClientFactory
    {
        private readonly HttpMessageHandler _handler;

        public FakeFactory(HttpMessageHandler handler) => _handler = handler;

        public HttpClient CreateClient(string name) => new(_handler, disposeHandler: false);
    }

    private sealed class FakeHandler : HttpMessageHandler
    {
        private readonly Dictionary<string, Queue<Func<HttpResponseMessage>>> _responses = new();
        private readonly Stopwatch _clock = Stopwatch.StartNew();

        public List<(string Path, string? UserAgent, TimeSpan At)> Requests { get; } = new();

        public void Robots(HttpStatusCode status, string body) =>
            Respond(new Uri("https://cars.test/robots.txt"), status, body, times: 100);

        public void Respond(Uri uri, HttpStatusCode status, string body, int? retryAfterSeconds = null, int times = 1)
        {
            if (!_responses.TryGetValue(uri.AbsolutePath, out var queue))
            {
                _responses[uri.AbsolutePath] = queue = new Queue<Func<HttpResponseMessage>>();
            }

            for (var i = 0; i < times; i++)
            {
                queue.Enqueue(() =>
                {
                    var response = new HttpResponseMessage(status) { Content = new StringContent(body) };
                    if (retryAfterSeconds.HasValue)
                    {
                        response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(retryAfterSeconds.Value));
                    }

                    return response;
                });
            }
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            lock (Requests)
            {
                Requests.Add((request.RequestUri!.AbsolutePath, request.Headers.UserAgent.ToString(), _clock.Elapsed));
            }

            var path = request.RequestUri!.AbsolutePath;
            if (!_responses.TryGetValue(path, out var queue) || queue.Count == 0)
            {
                throw new InvalidOperationException($"Unexpected request to {path}");
            }

            return Task.FromResult(queue.Dequeue()());
        }
    }
}
