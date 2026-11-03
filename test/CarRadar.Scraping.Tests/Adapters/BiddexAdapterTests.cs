using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using CarRadar.Fixtures;
using CarRadar.Scraping;
using CarRadar.Scraping.Adapters.Biddex;
using CarRadar.Scraping.Http;
using CarRadar.Sources;
using Shouldly;
using Xunit;

namespace CarRadar.Adapters;

public class BiddexAdapterTests
{
    private const string Base = "https://www.biddex.com/ar/cars/used";
    private const string Bmw = "https://www.biddex.com/ar/product/bmw-bmw-318i-exclusive-5-2017-black-gasoline-13096/details";
    private const string Opel = "https://www.biddex.com/ar/product/opel-opel-astra-enjoy-1-2020-black-gasoline-7070/details";
    private const string Renault = "https://www.biddex.com/ar/product/renault-renault-fluence-pe-2011-gray-gasoline-9624/details";

    private readonly FakeSite _site = new();

    private static SourceOptions Options(int maxPages = 10) => new() { SourceName = SourceNames.Biddex, BaseUrl = Base, MaxPages = maxPages };

    private void ServeAllAds()
    {
        _site.Pages[Base] = () => Fixture.Read("Biddex/list-page-1.html");
        _site.Pages[Base + "?page=2"] = () => Fixture.Read("Biddex/list-past-end.html");
        _site.Pages[Bmw] = () => Fixture.Read("Biddex/detail-13096.html");
        _site.Pages[Opel] = () => Fixture.Read("Biddex/detail-13096.html").Replace("13096", "7070");
        _site.Pages[Renault] = () => Fixture.Read("Biddex/detail-13096.html").Replace("13096", "9624");
    }

    [Fact]
    public async Task Walks_the_pages_and_reads_every_ad()
    {
        ServeAllAds();
        var options = Options();

        var ads = await new BiddexAdapter(_site).FetchAsync(options, CancellationToken.None);

        ads.Select(a => a.ExternalId).ShouldBe(new[] { "13096", "7070", "9624" });
        options.Progress.ReachedEnd.ShouldBeTrue();
        options.Progress.PagesFetched.ShouldBe(5);
        options.Progress.PageErrors.ShouldBeEmpty();
        _site.Requested.ShouldBe(new[] { Base, Bmw, Opel, Renault, Base + "?page=2" });
    }

    [Fact]
    public async Task A_failed_ad_page_is_kept_as_listed_and_a_gone_one_is_not()
    {
        ServeAllAds();
        _site.Pages[Opel] = () => throw new HttpRequestException("connection reset");
        _site.Pages[Renault] = () => throw new PageNotFoundException(new Uri(Renault), 404);
        var options = Options();

        var ads = await new BiddexAdapter(_site).FetchAsync(options, CancellationToken.None);

        ads.Select(a => a.ExternalId).ShouldBe(new[] { "13096" });
        options.Progress.ReachedEnd.ShouldBeTrue();
        options.Progress.UnreadListingUrls.ShouldBe(new[] { Opel });
        options.Progress.PageErrors.Single().ShouldContain("connection reset");
    }

    [Fact]
    public async Task Being_refused_part_way_keeps_what_was_read_and_stops()
    {
        ServeAllAds();
        _site.Pages[Opel] = () => throw new SourceBlockedException("HTTP 403");
        var options = Options();

        var ads = await new BiddexAdapter(_site).FetchAsync(options, CancellationToken.None);

        ads.Select(a => a.ExternalId).ShouldBe(new[] { "13096" });
        options.Progress.BlockedReason.ShouldBe("HTTP 403");
        options.Progress.ReachedEnd.ShouldBeFalse();
        _site.Requested.ShouldNotContain(Renault);
    }

    [Fact]
    public async Task Being_refused_on_the_first_page_fails_the_run()
    {
        _site.Pages[Base] = () => throw new SourceBlockedException("HTTP 403");

        await Should.ThrowAsync<SourceBlockedException>(() => new BiddexAdapter(_site).FetchAsync(Options(), CancellationToken.None));
    }

    [Fact]
    public async Task Stopping_at_max_pages_is_not_a_complete_run()
    {
        ServeAllAds();
        var options = Options(maxPages: 1);

        var ads = await new BiddexAdapter(_site).FetchAsync(options, CancellationToken.None);

        ads.Count.ShouldBe(3);
        options.Progress.ReachedEnd.ShouldBeFalse();
        _site.Requested.ShouldNotContain(Base + "?page=2");
    }

    [Fact]
    public async Task A_site_that_repeats_its_last_page_ends_the_walk()
    {
        ServeAllAds();
        _site.Pages[Base + "?page=2"] = () => Fixture.Read("Biddex/list-page-1.html");
        var options = Options();

        await new BiddexAdapter(_site).FetchAsync(options, CancellationToken.None);

        options.Progress.ReachedEnd.ShouldBeTrue();
        _site.Requested.ShouldNotContain(Base + "?page=3");
    }

    [Theory]
    [InlineData(1, Base)]
    [InlineData(2, Base + "?page=2")]
    [InlineData(37, Base + "?page=37")]
    public void Page_urls(int page, string expected)
    {
        BiddexAdapter.PageUri(new Uri(Base), page).AbsoluteUri.ShouldBe(expected);
    }

    private sealed class FakeSite : IPoliteHttpClient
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
    }
}
