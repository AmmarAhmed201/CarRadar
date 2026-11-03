using System;
using System.Linq;
using System.Threading.Tasks;
using CarRadar.Listings;
using CarRadar.Normalization;
using CarRadar.Notifications;
using CarRadar.Settings;
using CarRadar.Sources;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Modularity;
using Volo.Abp.Timing;
using Xunit;

namespace CarRadar.Dashboard;

public abstract class DashboardAndDigestTests<TStartupModule> : CarRadarApplicationTestBase<TStartupModule>
    where TStartupModule : IAbpModule
{
    private readonly ListingManager _manager;
    private readonly IClock _clock;

    protected DashboardAndDigestTests()
    {
        _manager = GetRequiredService<ListingManager>();
        _clock = GetRequiredService<IClock>();
    }

    private static ListingSnapshot Ad(string id, decimal? price, string make = "Hyundai", string model = "Elantra", int year = 2016, int? governorateId = null)
    {
        var url = $"https://www.biddex.com/ar/product/car-{id}/details";
        return new ListingSnapshot
        {
            ExternalId = id,
            SourceUrl = url,
            UrlHash = UrlNormalizer.Hash(UrlNormalizer.Normalize(url)!),
            Make = make,
            Model = model,
            Year = year,
            Price = price,
            Kilometers = 120000,
            GovernorateId = governorateId,
            Governorate = governorateId.HasValue ? "Giza" : null
        };
    }

    private Task UpsertAsync(DateTime seenAt, params ListingSnapshot[] ads) =>
        WithUnitOfWorkAsync(async () =>
        {
            var biddex = await GetRequiredService<IRepository<Source, Guid>>().GetAsync(s => s.Name == SourceNames.Biddex);
            await _manager.UpsertAsync(biddex.Id, ads, seenAt);
        });

    /// <summary>Six Elantras 2016 (median 425k), one of them a 30% bargain; one a far-too-cheap 150k; two out of budget.</summary>
    private async Task SeedMarketAsync()
    {
        var now = _clock.Now;
        await UpsertAsync(now.AddDays(-3),
            Ad("e1", 400000), Ad("e2", 420000), Ad("e3", 430000), Ad("e4", 440000), Ad("e5", 450000),
            Ad("x1", 900000, "Kia", "Sportage", 2021), Ad("x2", 1500000, "Kia", "Sportage", 2021));
        await UpsertAsync(now.AddHours(-2), Ad("cheap", 300000), Ad("odd", 150000), Ad("noprice", null, "Kia", "Cerato", 2019));
    }

    [Fact]
    public async Task Best_value_needs_a_fair_sample_and_flags_the_implausible()
    {
        await SeedMarketAsync();

        var found = await WithUnitOfWorkAsync(() => GetRequiredService<BestValueFinder>().FindAsync(15m));

        found.Select(b => b.Listing.ExternalId).ShouldBe(new[] { "cheap", "odd" });
        var cheap = found[0];
        cheap.SampleSize.ShouldBe(7);
        cheap.MedianPrice.ShouldBe(420000m);
        cheap.PercentBelow.ShouldBe(28.6m);
        cheap.IsSuspicious.ShouldBeFalse();
        found[1].IsSuspicious.ShouldBeTrue(); // 64% below: more likely a typo or a down payment

        // The two Sportages are only two ads: no median, no verdict.
        found.ShouldNotContain(b => b.Listing.Make == "Kia");
    }

    [Fact]
    public async Task Dashboard_counts_and_charts()
    {
        await SeedMarketAsync();

        var dashboard = await GetRequiredService<IDashboardAppService>().GetAsync();

        dashboard.Budget.ShouldBe(CarRadarSettings.BudgetMaxEgpDefault);
        dashboard.ActiveCount.ShouldBe(10);
        dashboard.WithinBudgetCount.ShouldBe(7); // the unpriced ad is not "within budget"
        dashboard.NewLast24Hours.ShouldBe(3);
        dashboard.NewLast7Days.ShouldBe(10);
        dashboard.NewPerDay.Count.ShouldBe(30);
        dashboard.NewPerDay.Sum(d => d.Count).ShouldBe(10);
        dashboard.PriceBands.Sum(b => b.Count).ShouldBe(9);
        dashboard.PriceBands.Last().To.ShouldBeNull();
        dashboard.TopModelsWithinBudget.First().Model.ShouldBe("Elantra");
        dashboard.TopModelsWithinBudget.First().Count.ShouldBe(7);
        dashboard.BestValues.First().Listing.SourceName.ShouldBe(SourceNames.Biddex);
        dashboard.Sources.ShouldContain(s => s.Name == SourceNames.Biddex && s.ActiveCount == 10);
    }

    [Fact]
    public async Task Dashboard_lists_recent_price_drops()
    {
        await SeedMarketAsync();
        await UpsertAsync(_clock.Now.AddHours(-1), Ad("e5", 410000));

        var dashboard = await GetRequiredService<IDashboardAppService>().GetAsync();

        dashboard.PriceDropsLast7Days.ShouldBe(1);
        var drop = dashboard.RecentPriceDrops.Single();
        drop.Price.ShouldBe(410000m);
        drop.PreviousPrice.ShouldBe(450000m);
    }

    [Fact]
    public async Task Digest_covers_the_last_day_within_budget_and_links_to_the_ads()
    {
        await SeedMarketAsync();
        await UpsertAsync(_clock.Now.AddHours(-1), Ad("e5", 410000));

        var (digest, rendered) = await WithUnitOfWorkAsync(async () =>
        {
            var d = await GetRequiredService<DailyDigestBuilder>().BuildAsync(_clock.Now.AddHours(-24));
            return (d, await GetRequiredService<DailyDigestRenderer>().RenderAsync(d));
        });

        digest.NewCount.ShouldBe(2); // "cheap" and "odd"; the unpriced one cannot be within a budget
        digest.NewListings.Select(l => l.ExternalId).ShouldBe(new[] { "odd", "cheap" });
        digest.PriceDropCount.ShouldBe(1);
        digest.BestValues.Select(b => b.Listing.ExternalId).ShouldBe(new[] { "cheap" }); // the suspicious one is left out

        rendered.Subject.ShouldBe("CarRadar: 2 new cars and 1 price drops within your budget");
        rendered.Html.ShouldContain("href=\"https://www.biddex.com/ar/product/car-cheap/details\"");
        rendered.Html.ShouldContain("(was 450,000 EGP)");
        rendered.TelegramHtml.ShouldContain("<b>Best value</b>");
    }

    [Fact]
    public async Task Digest_respects_the_default_governorates()
    {
        var settings = GetRequiredService<ICarRadarSettingsAppService>();
        await SeedMarketAsync();
        var giza = await WithUnitOfWorkAsync(async () =>
            (await GetRequiredService<IRepository<Locations.Governorate, int>>().GetAsync(g => g.Code == "GIZ")).Id);
        await UpsertAsync(_clock.Now.AddHours(-1), Ad("giza1", 350000, governorateId: giza));

        var current = await settings.GetAsync();
        await settings.UpdateAsync(new UpdateCarRadarSettingsDto
        {
            BudgetMaxEgp = current.BudgetMaxEgp,
            DefaultGovernorates = "giz",
            DigestEnabled = true,
            MissedRunsBeforeRemoved = 3,
            BestValueThresholdPercent = 15
        });

        var digest = await WithUnitOfWorkAsync(() => GetRequiredService<DailyDigestBuilder>().BuildAsync(_clock.Now.AddHours(-24)));

        digest.NewListings.Select(l => l.ExternalId).ShouldBe(new[] { "giza1" });
    }

    [Fact]
    public async Task Sender_mails_the_digest_and_reports_each_channel()
    {
        var settings = GetRequiredService<ICarRadarSettingsAppService>();
        var mail = (CapturingEmailSender)GetRequiredService<Volo.Abp.Emailing.IEmailSender>();
        await SeedMarketAsync();

        // No address yet: the channel says why it did not send.
        (await GetRequiredService<DailyDigestSender>().SendAsync()).ShouldContain("Email: skipped, no digest e-mail address is set.");

        await settings.UpdateAsync(new UpdateCarRadarSettingsDto
        {
            BudgetMaxEgp = 500000,
            DigestEnabled = true,
            DigestEmail = "me@example.test",
            MissedRunsBeforeRemoved = 3,
            BestValueThresholdPercent = 15
        });
        mail.Sent.Clear();

        var results = await GetRequiredService<DailyDigestSender>().SendAsync();

        results.ShouldContain("Email: sent.");
        results.ShouldContain(r => r.StartsWith("Telegram: skipped"));
        var sent = mail.Sent.ShouldHaveSingleItem();
        sent.To.ShouldBe("me@example.test");
        sent.Subject.ShouldStartWith("CarRadar: 2 new cars");
    }

    [Fact]
    public async Task A_switched_off_digest_is_not_sent_but_a_test_one_is()
    {
        var settings = GetRequiredService<ICarRadarSettingsAppService>();
        var mail = (CapturingEmailSender)GetRequiredService<Volo.Abp.Emailing.IEmailSender>();
        await settings.UpdateAsync(new UpdateCarRadarSettingsDto
        {
            BudgetMaxEgp = 500000,
            DigestEnabled = false,
            DigestEmail = "me@example.test",
            MissedRunsBeforeRemoved = 3,
            BestValueThresholdPercent = 15
        });
        mail.Sent.Clear();

        (await GetRequiredService<DailyDigestSender>().SendAsync()).ShouldBe(new[] { "The daily digest is switched off." });
        mail.Sent.ShouldBeEmpty();

        // Nothing in the database at all, and still a test message goes out so the channel can be checked.
        (await settings.SendTestDigestAsync()).ShouldContain("Email: sent.");
        mail.Sent.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Settings_keep_the_telegram_token_secret_and_reject_unknown_governorates()
    {
        var settings = GetRequiredService<ICarRadarSettingsAppService>();
        var input = new UpdateCarRadarSettingsDto
        {
            BudgetMaxEgp = 450000,
            DefaultGovernorates = "cai, giz",
            DigestEnabled = true,
            TelegramBotToken = "123:secret",
            TelegramChatId = "42",
            MissedRunsBeforeRemoved = 4,
            BestValueThresholdPercent = 20
        };
        await settings.UpdateAsync(input);

        var saved = await settings.GetAsync();
        saved.BudgetMaxEgp.ShouldBe(450000m);
        saved.DefaultGovernorates.ShouldBe("CAI,GIZ");
        saved.HasTelegramBotToken.ShouldBeTrue();
        saved.MissedRunsBeforeRemoved.ShouldBe(4);

        // Saving again without retyping the token keeps it; an empty string removes it.
        input.TelegramBotToken = null;
        await settings.UpdateAsync(input);
        (await settings.GetAsync()).HasTelegramBotToken.ShouldBeTrue();
        input.TelegramBotToken = "";
        await settings.UpdateAsync(input);
        (await settings.GetAsync()).HasTelegramBotToken.ShouldBeFalse();

        input.DefaultGovernorates = "CAI, XYZ";
        var ex = await Should.ThrowAsync<UserFriendlyException>(() => settings.UpdateAsync(input));
        ex.Message.ShouldContain("XYZ");
    }

    [Fact]
    public async Task The_digest_address_can_be_cleared_but_not_mistyped()
    {
        var settings = GetRequiredService<ICarRadarSettingsAppService>();
        var input = new UpdateCarRadarSettingsDto
        {
            BudgetMaxEgp = 500000,
            DigestEnabled = true,
            DigestEmail = "me@example.test",
            MissedRunsBeforeRemoved = 3,
            BestValueThresholdPercent = 15
        };
        await settings.UpdateAsync(input);

        // The form sends "" when the field is emptied.
        input.DigestEmail = "";
        await settings.UpdateAsync(input);
        (await settings.GetAsync()).DigestEmail.ShouldBeNullOrEmpty();

        input.DigestEmail = "not an address";
        await Should.ThrowAsync<UserFriendlyException>(() => settings.UpdateAsync(input));
    }
}
