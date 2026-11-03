using System;
using System.Linq;
using System.Threading.Tasks;
using CarRadar.Locations;
using CarRadar.Normalization;
using CarRadar.Sources;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Modularity;
using Xunit;

namespace CarRadar.Listings;

public abstract class ListingAppServiceTests<TStartupModule> : CarRadarApplicationTestBase<TStartupModule>
    where TStartupModule : IAbpModule
{
    private static readonly DateTime Day1 = new(2026, 11, 1, 6, 0, 0);

    private readonly IListingAppService _service;
    private readonly ListingManager _manager;

    protected ListingAppServiceTests()
    {
        _service = GetRequiredService<IListingAppService>();
        _manager = GetRequiredService<ListingManager>();
    }

    private static ListingSnapshot Ad(string id, decimal? price, int? governorateId = null, string make = "Hyundai")
    {
        var url = $"https://www.biddex.com/ar/product/car-{id}/details";
        return new ListingSnapshot
        {
            ExternalId = id,
            SourceUrl = url,
            UrlHash = UrlNormalizer.Hash(UrlNormalizer.Normalize(url)!),
            Title = $"{make} car {id}",
            Make = make,
            Year = 2016,
            Price = price,
            GovernorateId = governorateId,
            Governorate = governorateId.HasValue ? "x" : null
        };
    }

    private Task<int> GovernorateIdAsync(string code) =>
        WithUnitOfWorkAsync(async () => (await GetRequiredService<IRepository<Governorate, int>>().GetAsync(g => g.Code == code)).Id);

    private Task UpsertAsync(DateTime seenAt, params ListingSnapshot[] ads) =>
        WithUnitOfWorkAsync(async () =>
        {
            var biddex = await GetRequiredService<IRepository<Source, Guid>>().GetAsync(s => s.Name == SourceNames.Biddex);
            await _manager.UpsertAsync(biddex.Id, ads, seenAt);
        });

    [Fact]
    public async Task Filters_by_budget_and_governorate_and_keeps_unknown_prices_out_of_a_price_filter()
    {
        var cairo = await GovernorateIdAsync("CAI");
        var giza = await GovernorateIdAsync("GIZ");
        await UpsertAsync(Day1, Ad("1", 450000, cairo), Ad("2", 650000, cairo), Ad("3", 300000, giza), Ad("4", null, cairo));

        var budget = await _service.GetListAsync(new GetListingsInput { PriceMax = 500000 });
        budget.Items.Select(l => l.Price).OrderBy(p => p).ShouldBe(new decimal?[] { 300000, 450000 });

        var inCairo = await _service.GetListAsync(new GetListingsInput { GovernorateIds = new() { cairo } });
        inCairo.TotalCount.ShouldBe(3);
        inCairo.Items.ShouldAllBe(l => l.SourceName == SourceNames.Biddex);
    }

    [Fact]
    public async Task Sorting_by_price_puts_unknown_prices_last()
    {
        await UpsertAsync(Day1, Ad("1", 450000), Ad("2", null), Ad("3", 300000));

        var cheapest = await _service.GetListAsync(new GetListingsInput { Sorting = ListingSorting.PriceAsc });
        cheapest.Items.Select(l => l.Price).ShouldBe(new decimal?[] { 300000, 450000, null });

        var dearest = await _service.GetListAsync(new GetListingsInput { Sorting = ListingSorting.PriceDesc });
        dearest.Items.Select(l => l.Price).ShouldBe(new decimal?[] { 450000, 300000, null });
    }

    [Fact]
    public async Task Search_price_drops_and_history()
    {
        await UpsertAsync(Day1, Ad("1", 450000, make: "Kia"), Ad("2", 500000));
        await UpsertAsync(Day1.AddDays(1), Ad("2", 470000));

        (await _service.GetListAsync(new GetListingsInput { Search = "kia" })).Items.Single().Make.ShouldBe("Kia");

        var dropped = (await _service.GetListAsync(new GetListingsInput { PriceDroppedOnly = true })).Items.Single();
        dropped.Price.ShouldBe(470000);
        dropped.PreviousPrice.ShouldBe(500000);

        var history = await _service.GetPriceHistoryAsync(dropped.Id);
        history.Select(h => h.Price).ShouldBe(new decimal[] { 500000, 470000 });
    }

    [Fact]
    public async Task Add_by_link_saves_a_manual_listing_with_canonical_names()
    {
        var newCairo = await WithUnitOfWorkAsync(() => GetRequiredService<IRepository<City, int>>().GetAsync(c => c.NameEn == "New Cairo"));

        var created = await _service.CreateManualAsync(new CreateManualListingDto
        {
            SourceUrl = "https://www.facebook.com/marketplace/item/123456/?ref=search",
            Price = 420000,
            Make = "هيونداي",
            Model = "النترا",
            Year = 2015,
            Kilometers = 140000,
            CityId = newCairo.Id,
            Note = "Seller is in Rehab"
        });

        created.SourceName.ShouldBe(SourceNames.Manual);
        created.SourceUrl.ShouldBe("https://www.facebook.com/marketplace/item/123456/?ref=search");
        created.Make.ShouldBe("Hyundai");
        created.Model.ShouldBe("Elantra");
        created.Governorate.ShouldBe("Cairo");
        created.City.ShouldBe("New Cairo");
        created.Notes.Single().Text.ShouldBe("Seller is in Rehab");
        (await _service.GetPriceHistoryAsync(created.Id)).Single().Price.ShouldBe(420000);
    }

    [Fact]
    public async Task Add_by_link_rejects_a_repeat_and_a_non_link()
    {
        await _service.CreateManualAsync(new CreateManualListingDto { SourceUrl = "https://www.facebook.com/marketplace/item/777/" });

        var repeat = await Should.ThrowAsync<BusinessException>(() =>
            _service.CreateManualAsync(new CreateManualListingDto { SourceUrl = "https://m.facebook.com/marketplace/item/777?mibextid=abc" }));
        repeat.Code.ShouldBe(CarRadarDomainErrorCodes.DuplicateListingUrl);

        var notALink = await Should.ThrowAsync<BusinessException>(() =>
            _service.CreateManualAsync(new CreateManualListingDto { SourceUrl = "facebook marketplace elantra" }));
        notALink.Code.ShouldBe(CarRadarDomainErrorCodes.InvalidListingUrl);
    }

    [Fact]
    public async Task Unknown_make_is_kept_as_typed_and_nothing_else_is_filled_in()
    {
        var created = await _service.CreateManualAsync(new CreateManualListingDto
        {
            SourceUrl = "https://example.test/ad/1",
            Make = "BrandX"
        });

        created.Make.ShouldBe("BrandX");
        created.Model.ShouldBeNull();
        created.Price.ShouldBeNull();
        created.Year.ShouldBeNull();
        created.Governorate.ShouldBeNull();
    }

    [Fact]
    public async Task Favorites_and_notes_belong_to_the_user()
    {
        await UpsertAsync(Day1, Ad("1", 450000), Ad("2", 460000));
        var first = (await _service.GetListAsync(new GetListingsInput { Sorting = ListingSorting.PriceAsc })).Items[0];

        await _service.MarkFavoriteAsync(first.Id, true);
        await _service.MarkFavoriteAsync(first.Id, true); // twice is fine

        var favorites = await _service.GetListAsync(new GetListingsInput { FavoritesOnly = true });
        favorites.Items.Single().IsFavorite.ShouldBeTrue();

        var note = await _service.AddNoteAsync(first.Id, new AddListingNoteDto { Text = "  called, wants 430k " });
        note.Text.ShouldBe("called, wants 430k");
        (await _service.GetAsync(first.Id)).Notes.Count.ShouldBe(1);

        await _service.DeleteNoteAsync(first.Id, note.Id);
        await _service.MarkFavoriteAsync(first.Id, false);

        var detail = await _service.GetAsync(first.Id);
        detail.Notes.ShouldBeEmpty();
        detail.IsFavorite.ShouldBeFalse();
    }
}
