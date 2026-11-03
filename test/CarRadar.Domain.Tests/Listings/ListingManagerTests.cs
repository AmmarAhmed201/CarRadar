using System;
using System.Linq;
using System.Threading.Tasks;
using CarRadar.Normalization;
using CarRadar.Sources;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Modularity;
using Xunit;

namespace CarRadar.Listings;

public abstract class ListingManagerTests<TStartupModule> : CarRadarDomainTestBase<TStartupModule>
    where TStartupModule : IAbpModule
{
    private static readonly DateTime Day1 = new(2026, 11, 1, 6, 0, 0, DateTimeKind.Utc);

    private readonly ListingManager _manager;
    private readonly IRepository<Listing, Guid> _listings;
    private readonly IRepository<ListingPriceHistory, Guid> _history;
    private readonly IRepository<Source, Guid> _sources;

    protected ListingManagerTests()
    {
        _manager = GetRequiredService<ListingManager>();
        _listings = GetRequiredService<IRepository<Listing, Guid>>();
        _history = GetRequiredService<IRepository<ListingPriceHistory, Guid>>();
        _sources = GetRequiredService<IRepository<Source, Guid>>();
    }

    private Task<Guid> SourceIdAsync(string name) =>
        WithUnitOfWorkAsync(async () => (await _sources.GetAsync(s => s.Name == name)).Id);

    private static ListingSnapshot Ad(string id, decimal? price, int? km = 100000, string? title = "Hyundai Elantra 2016")
    {
        var url = $"https://www.biddex.com/ar/cars/used/{id}";
        return new ListingSnapshot
        {
            ExternalId = id,
            SourceUrl = url,
            UrlHash = UrlNormalizer.Hash(UrlNormalizer.Normalize(url)!),
            Title = title,
            Make = "Hyundai",
            Model = "Elantra",
            Year = 2016,
            Kilometers = km,
            Price = price,
            PriceText = price?.ToString()
        };
    }

    private Task<Listing> GetListingAsync(Guid sourceId, string externalId) =>
        WithUnitOfWorkAsync(() => _listings.GetAsync(l => l.SourceId == sourceId && l.ExternalId == externalId));

    private Task<decimal[]> HistoryAsync(Guid listingId) =>
        WithUnitOfWorkAsync(async () => (await _history.GetListAsync(h => h.ListingId == listingId))
            .OrderBy(h => h.ObservedAt).Select(h => h.Price).ToArray());

    [Fact]
    public async Task New_ads_are_inserted_with_a_first_price_history_row()
    {
        var sourceId = await SourceIdAsync(SourceNames.Biddex);

        var result = await WithUnitOfWorkAsync(() =>
            _manager.UpsertAsync(sourceId, new[] { Ad("n1", 450000), Ad("n2", null) }, Day1));

        result.ShouldBe(new UpsertResult(2, 2, 0, 0));
        var n1 = await GetListingAsync(sourceId, "n1");
        n1.Status.ShouldBe(ListingStatus.Active);
        n1.FirstSeenAt.ShouldBe(Day1);
        (await HistoryAsync(n1.Id)).ShouldBe(new[] { 450000m });

        // No price, no history row: we never invent one.
        var n2 = await GetListingAsync(sourceId, "n2");
        n2.Price.ShouldBeNull();
        (await HistoryAsync(n2.Id)).ShouldBeEmpty();
    }

    [Fact]
    public async Task History_gets_a_row_only_when_the_price_changes()
    {
        var sourceId = await SourceIdAsync(SourceNames.Biddex);

        await WithUnitOfWorkAsync(() => _manager.UpsertAsync(sourceId, new[] { Ad("p1", 450000) }, Day1));
        var same = await WithUnitOfWorkAsync(() => _manager.UpsertAsync(sourceId, new[] { Ad("p1", 450000) }, Day1.AddDays(1)));
        var dropped = await WithUnitOfWorkAsync(() => _manager.UpsertAsync(sourceId, new[] { Ad("p1", 430000) }, Day1.AddDays(2)));

        same.ShouldBe(new UpsertResult(1, 0, 0, 0));
        dropped.ShouldBe(new UpsertResult(1, 0, 1, 1));

        var listing = await GetListingAsync(sourceId, "p1");
        listing.Price.ShouldBe(430000);
        listing.PreviousPrice.ShouldBe(450000);
        listing.PriceChangedAt.ShouldBe(Day1.AddDays(2));
        listing.LastSeenAt.ShouldBe(Day1.AddDays(2));
        (await HistoryAsync(listing.Id)).ShouldBe(new[] { 450000m, 430000m });
    }

    [Fact]
    public async Task A_missing_value_in_a_later_run_does_not_erase_what_was_seen()
    {
        var sourceId = await SourceIdAsync(SourceNames.Biddex);

        await WithUnitOfWorkAsync(() => _manager.UpsertAsync(sourceId, new[] { Ad("k1", 450000, km: 120000) }, Day1));
        await WithUnitOfWorkAsync(() => _manager.UpsertAsync(sourceId, new[] { Ad("k1", null, km: null) }, Day1.AddDays(1)));

        var listing = await GetListingAsync(sourceId, "k1");
        listing.Price.ShouldBe(450000);
        listing.Kilometers.ShouldBe(120000);
        listing.PriceText.ShouldBeNull(); // the raw text follows the latest observation
    }

    [Fact]
    public async Task Duplicates_in_one_batch_are_stored_once()
    {
        var sourceId = await SourceIdAsync(SourceNames.Biddex);

        var result = await WithUnitOfWorkAsync(() =>
            _manager.UpsertAsync(sourceId, new[] { Ad("d1", 450000), Ad("d1", 440000) }, Day1));

        result.New.ShouldBe(1);
        (await GetListingAsync(sourceId, "d1")).Price.ShouldBe(440000);
    }

    [Fact]
    public async Task Ads_missing_from_three_complete_runs_are_marked_removed_and_come_back_when_seen()
    {
        var sourceId = await SourceIdAsync(SourceNames.CarSemsar);
        await WithUnitOfWorkAsync(() => _manager.UpsertAsync(sourceId, new[] { Ad("r1", 300000), Ad("r2", 310000) }, Day1));

        for (var run = 1; run <= 3; run++)
        {
            var started = Day1.AddDays(run);
            await WithUnitOfWorkAsync(() => _manager.UpsertAsync(sourceId, new[] { Ad("r2", 310000) }, started));
            var removed = await WithUnitOfWorkAsync(() => _manager.MarkUnseenAsync(sourceId, started, 3, started));

            removed.ShouldBe(run == 3 ? 1 : 0);
            (await GetListingAsync(sourceId, "r1")).Status.ShouldBe(run == 3 ? ListingStatus.Removed : ListingStatus.Active);
        }

        (await GetListingAsync(sourceId, "r2")).Status.ShouldBe(ListingStatus.Active);

        var back = Day1.AddDays(10);
        await WithUnitOfWorkAsync(() => _manager.UpsertAsync(sourceId, new[] { Ad("r1", 300000) }, back));
        var r1 = await GetListingAsync(sourceId, "r1");
        r1.Status.ShouldBe(ListingStatus.Active);
        r1.MissedRunCount.ShouldBe(0);
        r1.RemovedAt.ShouldBeNull();
    }

    [Fact]
    public async Task Manual_listings_cannot_repeat_a_link()
    {
        var manualId = await SourceIdAsync(SourceNames.Manual);
        var url = "https://www.facebook.com/marketplace/item/555/?ref=feed";
        var snapshot = new ListingSnapshot
        {
            SourceUrl = url,
            UrlHash = UrlNormalizer.Hash(UrlNormalizer.Normalize(url)!),
            Price = 400000
        };

        var created = await WithUnitOfWorkAsync(() => _manager.CreateManualAsync(manualId, snapshot, Day1));
        created.ExternalId.ShouldStartWith(ListingConsts.UrlHashExternalIdPrefix);
        (await HistoryAsync(created.Id)).ShouldBe(new[] { 400000m });

        var sameAdOtherLink = snapshot with { SourceUrl = "https://m.facebook.com/marketplace/item/555" };
        var ex = await Should.ThrowAsync<BusinessException>(() =>
            WithUnitOfWorkAsync(() => _manager.CreateManualAsync(manualId, sameAdOtherLink, Day1)));
        ex.Code.ShouldBe(CarRadarDomainErrorCodes.DuplicateListingUrl);
    }
}
