using System;
using System.Linq;
using System.Threading.Tasks;
using CarRadar.Listings;
using CarRadar.ScrapeRuns;
using CarRadar.Sources;
using Microsoft.Extensions.Options;
using Shouldly;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Modularity;
using Volo.Abp.Timing;
using Xunit;

namespace CarRadar.Scraping;

public abstract class ScrapeRunnerTests<TStartupModule> : CarRadarDomainTestBase<TStartupModule>
    where TStartupModule : IAbpModule
{
    private readonly ScrapeRunner _runner;
    private readonly FakeListingSourceAdapter _site;
    private readonly IRepository<Source, Guid> _sources;
    private readonly IRepository<Listing, Guid> _listings;
    private readonly IRepository<ScrapeRun, Guid> _runs;

    protected ScrapeRunnerTests()
    {
        _runner = GetRequiredService<ScrapeRunner>();
        _site = GetRequiredService<FakeListingSourceAdapter>();
        _sources = GetRequiredService<IRepository<Source, Guid>>();
        _listings = GetRequiredService<IRepository<Listing, Guid>>();
        _runs = GetRequiredService<IRepository<ScrapeRun, Guid>>();
    }

    private static string Url(string id) => $"https://www.biddex.com/ar/product/car-{id}/details";

    private static RawListing Ad(string id, decimal price = 450000) => new()
    {
        ExternalId = id,
        SourceUrl = Url(id),
        Title = "هيونداي النترا 2016",
        PriceValue = price,
        PriceCurrency = "EGP",
        KilometersText = "120000"
    };

    private Task<Source> SourceAsync(string name) =>
        WithUnitOfWorkAsync(() => _sources.GetAsync(s => s.Name == name));

    private Task<Listing[]> ListingsAsync(Guid sourceId) =>
        WithUnitOfWorkAsync(async () => (await _listings.GetListAsync(l => l.SourceId == sourceId)).OrderBy(l => l.ExternalId).ToArray());

    private async Task<ScrapeRun> RunAsync(Guid sourceId, bool manual = false) =>
        (await _runner.RunAsync(sourceId, manual)).ShouldNotBeNull();

    [Fact]
    public async Task A_complete_run_stores_listings_and_logs_the_run()
    {
        var source = await SourceAsync(SourceNames.Biddex);
        _site.Behaviour = o =>
        {
            o.Progress.PagesFetched = 3;
            o.Progress.ReachedEnd = true;
            return new[] { Ad("1"), Ad("2", 300000) };
        };

        var run = await RunAsync(source.Id);

        run.Status.ShouldBe(ScrapeRunStatus.Succeeded);
        run.ErrorMessage.ShouldBeNull();
        run.PagesFetched.ShouldBe(3);
        run.ListingsFound.ShouldBe(2);
        run.NewCount.ShouldBe(2);
        run.FinishedAt.ShouldNotBeNull();

        var listings = await ListingsAsync(source.Id);
        listings.Select(l => l.Price).ShouldBe(new decimal?[] { 450000, 300000 });
        listings[0].Make.ShouldBe("Hyundai");
        listings[0].SourceUrl.ShouldBe(Url("1"));

        var after = await SourceAsync(SourceNames.Biddex);
        after.LastStatus.ShouldBe(ScrapeRunStatus.Succeeded);
        after.LastRunAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task Ads_gone_for_three_complete_runs_are_removed_but_listed_unread_ones_are_not()
    {
        var source = await SourceAsync(SourceNames.Biddex);
        _site.Behaviour = o => { o.Progress.ReachedEnd = true; return new[] { Ad("1"), Ad("2"), Ad("3") }; };
        await RunAsync(source.Id);

        // Ad 2 is still listed but its page fails to load; ad 3 is gone.
        _site.Behaviour = o =>
        {
            o.Progress.ReachedEnd = true;
            o.Progress.UnreadListingUrls.Add(Url("2"));
            o.Progress.AddPageError(Url("2"), "timeout");
            return new[] { Ad("1") };
        };

        ScrapeRun last = null!;
        for (var i = 0; i < 3; i++)
        {
            last = await RunAsync(source.Id);
        }

        last.Status.ShouldBe(ScrapeRunStatus.PartiallySucceeded);
        last.RemovedCount.ShouldBe(1);
        (await ListingsAsync(source.Id)).Select(l => l.Status)
            .ShouldBe(new[] { ListingStatus.Active, ListingStatus.Active, ListingStatus.Removed });
    }

    [Fact]
    public async Task An_incomplete_run_never_removes_anything()
    {
        var source = await SourceAsync(SourceNames.Biddex);
        _site.Behaviour = o => { o.Progress.ReachedEnd = true; return new[] { Ad("1"), Ad("2") }; };
        await RunAsync(source.Id);

        _site.Behaviour = o => new[] { Ad("1") }; // stopped at MaxPages: ReachedEnd stays false
        for (var i = 0; i < 4; i++)
        {
            var run = await RunAsync(source.Id);
            run.Status.ShouldBe(ScrapeRunStatus.PartiallySucceeded);
            run.ErrorMessage!.ShouldContain("last result page");
        }

        (await ListingsAsync(source.Id)).ShouldAllBe(l => l.Status == ListingStatus.Active);
    }

    [Fact]
    public async Task A_block_part_way_keeps_the_ads_read_so_far()
    {
        var source = await SourceAsync(SourceNames.Biddex);
        _site.Behaviour = o =>
        {
            o.Progress.ReachedEnd = false;
            o.Progress.BlockedReason = "www.biddex.com answered HTTP 403";
            return new[] { Ad("1") };
        };

        var run = await RunAsync(source.Id);

        run.Status.ShouldBe(ScrapeRunStatus.PartiallySucceeded);
        run.ErrorMessage!.ShouldContain("HTTP 403");
        (await ListingsAsync(source.Id)).Length.ShouldBe(1);
    }

    [Fact]
    public async Task A_refused_site_is_logged_as_blocked()
    {
        var source = await SourceAsync(SourceNames.Biddex);
        _site.Behaviour = _ => throw new SourceBlockedException("robots.txt of www.biddex.com does not allow /ar/cars/used.");

        var run = await RunAsync(source.Id);

        run.Status.ShouldBe(ScrapeRunStatus.Blocked);
        run.ErrorMessage.ShouldBe("robots.txt of www.biddex.com does not allow /ar/cars/used.");
        (await SourceAsync(SourceNames.Biddex)).LastStatus.ShouldBe(ScrapeRunStatus.Blocked);
    }

    [Fact]
    public async Task An_empty_result_is_a_failure_and_never_counts_as_everything_sold()
    {
        var source = await SourceAsync(SourceNames.Biddex);
        _site.Behaviour = o => { o.Progress.ReachedEnd = true; return new[] { Ad("1") }; };
        await RunAsync(source.Id);

        _site.Behaviour = o => { o.Progress.ReachedEnd = true; return Array.Empty<RawListing>(); };
        for (var i = 0; i < 3; i++)
        {
            var run = await RunAsync(source.Id);
            run.Status.ShouldBe(ScrapeRunStatus.Failed);
            run.ErrorMessage!.ShouldContain("layout");
        }

        (await ListingsAsync(source.Id)).Single().Status.ShouldBe(ListingStatus.Active);
    }

    [Fact]
    public async Task A_crashing_adapter_fails_the_run_with_its_message()
    {
        var source = await SourceAsync(SourceNames.Biddex);
        _site.Behaviour = _ => throw new InvalidOperationException("boom");

        var run = await RunAsync(source.Id);

        run.Status.ShouldBe(ScrapeRunStatus.Failed);
        run.ErrorMessage.ShouldBe("InvalidOperationException: boom");
    }

    [Fact]
    public async Task A_switched_off_adapter_or_a_source_without_one_does_not_run()
    {
        GetRequiredService<IOptions<ScrapingOptions>>().Value.Adapters[SourceNames.Biddex] = false;
        var biddex = await SourceAsync(SourceNames.Biddex);

        var off = await RunAsync(biddex.Id);
        off.Status.ShouldBe(ScrapeRunStatus.Failed);
        off.ErrorMessage!.ShouldContain("Scraping:Adapters:Biddex");

        var carSemsar = await SourceAsync(SourceNames.CarSemsar);
        (await RunAsync(carSemsar.Id)).ErrorMessage!.ShouldContain("no adapter");

        _site.Calls.ShouldBe(0);
    }

    [Fact]
    public async Task A_disabled_source_only_runs_when_asked_by_hand()
    {
        var source = await SourceAsync(SourceNames.Biddex);
        await WithUnitOfWorkAsync(async () =>
        {
            var s = await _sources.GetAsync(source.Id);
            s.Disable();
            await _sources.UpdateAsync(s);
        });
        _site.Behaviour = o => { o.Progress.ReachedEnd = true; return new[] { Ad("1") }; };

        (await _runner.RunAsync(source.Id, triggeredManually: false)).ShouldBeNull();
        var manual = await RunAsync(source.Id, manual: true);

        manual.TriggeredManually.ShouldBeTrue();
        manual.Status.ShouldBe(ScrapeRunStatus.Succeeded);
        _site.Calls.ShouldBe(1);
    }

    [Fact]
    public async Task A_run_in_progress_blocks_a_second_one_until_it_goes_stale()
    {
        var source = await SourceAsync(SourceNames.Biddex);
        var now = GetRequiredService<IClock>().Now;
        var running = new ScrapeRun(Guid.NewGuid(), source.Id, now.AddMinutes(-30), triggeredManually: false);
        await WithUnitOfWorkAsync(() => _runs.InsertAsync(running));
        _site.Behaviour = o => { o.Progress.ReachedEnd = true; return new[] { Ad("1") }; };

        (await _runner.RunAsync(source.Id, triggeredManually: true)).ShouldBeNull();
        _site.Calls.ShouldBe(0);

        var dead = new ScrapeRun(Guid.NewGuid(), source.Id, now.AddHours(-7), triggeredManually: false);
        await WithUnitOfWorkAsync(async () =>
        {
            await _runs.DeleteAsync(running.Id);
            await _runs.InsertAsync(dead);
        });

        (await RunAsync(source.Id)).Status.ShouldBe(ScrapeRunStatus.Succeeded);
        var closed = await WithUnitOfWorkAsync(() => _runs.GetAsync(dead.Id));
        closed.Status.ShouldBe(ScrapeRunStatus.Failed);
        closed.ErrorMessage!.ShouldContain("never finished");
    }
}
