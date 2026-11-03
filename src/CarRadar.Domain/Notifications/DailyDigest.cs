using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using CarRadar.Listings;
using CarRadar.Localization;
using CarRadar.Locations;
using CarRadar.ScrapeRuns;
using CarRadar.Settings;
using CarRadar.Sources;
using Microsoft.Extensions.Localization;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;
using Volo.Abp.Localization;
using Volo.Abp.Settings;

namespace CarRadar.Notifications;

/// <summary>What the morning message says: new ads and price drops within the budget, the best values, and sources in trouble.</summary>
public sealed class DailyDigest
{
    public required DateTime Since { get; init; }
    public required DateTime GeneratedAt { get; init; }
    public required decimal Budget { get; init; }
    public required int NewCount { get; init; }
    public required IReadOnlyList<Listing> NewListings { get; init; }
    public required int PriceDropCount { get; init; }
    public required IReadOnlyList<Listing> PriceDrops { get; init; }
    public required IReadOnlyList<BestValue> BestValues { get; init; }
    public required IReadOnlyList<Source> SourcesWithProblems { get; init; }
    public required IReadOnlyDictionary<Guid, string> SourceNames { get; init; }

    /// <summary>Nothing worth a message: no new ads, no drops, no bargains, no broken sources.</summary>
    public bool IsEmpty => NewCount == 0 && PriceDropCount == 0 && BestValues.Count == 0 && SourcesWithProblems.Count == 0;
}

public class DailyDigestBuilder : DomainService
{
    public const int MaxNewListings = 15;
    public const int MaxPriceDrops = 10;
    public const int MaxBestValues = 5;

    private readonly IRepository<Listing, Guid> _listingRepository;
    private readonly IRepository<Source, Guid> _sourceRepository;
    private readonly IRepository<Governorate, int> _governorateRepository;
    private readonly BestValueFinder _bestValueFinder;
    private readonly ISettingProvider _settingProvider;

    public DailyDigestBuilder(
        IRepository<Listing, Guid> listingRepository,
        IRepository<Source, Guid> sourceRepository,
        IRepository<Governorate, int> governorateRepository,
        BestValueFinder bestValueFinder,
        ISettingProvider settingProvider)
    {
        _listingRepository = listingRepository;
        _sourceRepository = sourceRepository;
        _governorateRepository = governorateRepository;
        _bestValueFinder = bestValueFinder;
        _settingProvider = settingProvider;
    }

    public async Task<DailyDigest> BuildAsync(DateTime since)
    {
        var budget = await _settingProvider.GetAsync(CarRadarSettings.BudgetMaxEgp, CarRadarSettings.BudgetMaxEgpDefault);
        var threshold = await _settingProvider.GetAsync(CarRadarSettings.BestValueThresholdPercent, 15m);
        var governorateIds = await DefaultGovernorateIdsAsync();

        var active = (await _listingRepository.GetQueryableAsync())
            .Where(l => l.Status == ListingStatus.Active && l.Price != null && l.Price <= budget)
            .WhereIf(governorateIds.Count > 0, l => l.GovernorateId != null && governorateIds.Contains(l.GovernorateId.Value));

        var fresh = active.Where(l => l.FirstSeenAt >= since);
        var drops = active.Where(l => l.PriceChangedAt >= since && l.PreviousPrice != null && l.Price < l.PreviousPrice);

        var bestValues = (await _bestValueFinder.FindAsync(threshold, budget, governorateIds, take: MaxBestValues * 2))
            .Where(b => !b.IsSuspicious)
            .Take(MaxBestValues)
            .ToList();

        var sources = await _sourceRepository.GetListAsync();
        return new DailyDigest
        {
            Since = since,
            GeneratedAt = Clock.Now,
            Budget = budget,
            NewCount = await AsyncExecuter.CountAsync(fresh),
            NewListings = await AsyncExecuter.ToListAsync(fresh.OrderBy(l => l.Price).Take(MaxNewListings)),
            PriceDropCount = await AsyncExecuter.CountAsync(drops),
            PriceDrops = await AsyncExecuter.ToListAsync(drops.OrderByDescending(l => l.PreviousPrice - l.Price).Take(MaxPriceDrops)),
            BestValues = bestValues,
            SourcesWithProblems = sources
                .Where(s => s.IsEnabled && s.LastRunAt >= since && s.LastStatus is ScrapeRunStatus.Failed or ScrapeRunStatus.Blocked)
                .OrderBy(s => s.Name)
                .ToList(),
            SourceNames = sources.ToDictionary(s => s.Id, s => s.Name)
        };
    }

    private async Task<List<int>> DefaultGovernorateIdsAsync()
    {
        var codes = ((await _settingProvider.GetOrNullAsync(CarRadarSettings.DefaultGovernorates)) ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(c => c.ToUpperInvariant())
            .ToList();
        if (codes.Count == 0)
        {
            return new List<int>();
        }

        return (await _governorateRepository.GetListAsync(g => codes.Contains(g.Code))).Select(g => g.Id).ToList();
    }
}

/// <summary>Turns a digest into an e-mail (HTML) or a Telegram message, in the site's default language.</summary>
public class DailyDigestRenderer : DomainService
{
    private readonly IStringLocalizer<CarRadarResource> _l;
    private readonly ISettingProvider _settingProvider;

    public DailyDigestRenderer(IStringLocalizer<CarRadarResource> localizer, ISettingProvider settingProvider)
    {
        _l = localizer;
        _settingProvider = settingProvider;
    }

    public sealed record Rendered(string Subject, string Html, string TelegramHtml);

    public async Task<Rendered> RenderAsync(DailyDigest digest)
    {
        var language = await _settingProvider.GetOrNullAsync(LocalizationSettingNames.DefaultLanguage) ?? "en";
        using (CultureHelper.Use(language))
        {
            var culture = language.StartsWith("ar", StringComparison.OrdinalIgnoreCase)
                ? new CultureInfo("ar-EG")
                : new CultureInfo("en-US");
            var subject = _l["Digest:Subject", digest.NewCount.ToString(culture), digest.PriceDropCount.ToString(culture)].Value;
            return new Rendered(subject, Html(digest, culture), Telegram(digest, culture));
        }
    }

    private string Html(DailyDigest d, CultureInfo culture)
    {
        var rtl = culture.TextInfo.IsRightToLeft;
        var html = new StringBuilder();
        html.Append($"<div dir=\"{(rtl ? "rtl" : "ltr")}\" style=\"font-family:Segoe UI,Tahoma,Arial,sans-serif;font-size:14px;color:#222\">");
        html.Append($"<p>{E(_l["Digest:Intro", Money(d.Budget, culture)])}</p>");

        Section(html, _l["Digest:NewListings", d.NewCount.ToString(culture)], d.NewListings.Select(l => Line(l, d, culture, html: true)), d.NewCount > d.NewListings.Count);
        Section(html, _l["Digest:PriceDrops", d.PriceDropCount.ToString(culture)], d.PriceDrops.Select(l => DropLine(l, d, culture, html: true)), d.PriceDropCount > d.PriceDrops.Count);
        Section(html, _l["Digest:BestValues"], d.BestValues.Select(b => BestLine(b, d, culture, html: true)), false);
        Section(html, _l["Digest:SourceProblems"], d.SourcesWithProblems.Select(s => E($"{s.Name}: {s.LastError}")), false);

        html.Append($"<p style=\"color:#777;font-size:12px\">{E(_l["Digest:Footer"])}</p></div>");
        return html.ToString();
    }

    private static void Section(StringBuilder html, string title, IEnumerable<string> lines, bool more)
    {
        var items = lines.ToList();
        if (items.Count == 0)
        {
            return;
        }

        html.Append($"<h3 style=\"margin:16px 0 6px\">{E(title)}</h3><ul style=\"padding-inline-start:20px;margin:0\">");
        foreach (var item in items)
        {
            html.Append($"<li style=\"margin-bottom:4px\">{item}</li>");
        }

        html.Append("</ul>");
        if (more)
        {
            html.Append("<p style=\"margin:4px 0;color:#777\">…</p>");
        }
    }

    private string Telegram(DailyDigest d, CultureInfo culture)
    {
        var text = new StringBuilder();
        text.AppendLine($"<b>{E(_l["Digest:Intro", Money(d.Budget, culture)])}</b>");

        void Block(string title, IEnumerable<string> lines)
        {
            var items = lines.ToList();
            if (items.Count == 0)
            {
                return;
            }

            text.AppendLine().AppendLine($"<b>{E(title)}</b>");
            foreach (var item in items)
            {
                text.AppendLine("• " + item);
            }
        }

        Block(_l["Digest:NewListings", d.NewCount.ToString(culture)], d.NewListings.Take(10).Select(l => Line(l, d, culture, html: true)));
        Block(_l["Digest:PriceDrops", d.PriceDropCount.ToString(culture)], d.PriceDrops.Take(5).Select(l => DropLine(l, d, culture, html: true)));
        Block(_l["Digest:BestValues"], d.BestValues.Select(b => BestLine(b, d, culture, html: true)));
        Block(_l["Digest:SourceProblems"], d.SourcesWithProblems.Select(s => E($"{s.Name}: {s.LastError}")));
        return text.ToString();
    }

    /// <summary>"Hyundai Elantra 2016 · 135,000 km · Giza — 430,000 EGP (Biddex)", linked to the original ad.</summary>
    private string Line(Listing l, DailyDigest d, CultureInfo culture, bool html)
    {
        var name = string.Join(' ', new[] { l.Make, l.Model, l.Year?.ToString(CultureInfo.InvariantCulture) }.Where(s => !string.IsNullOrEmpty(s)));
        if (name.Length == 0)
        {
            name = l.Title ?? _l["Listing:Untitled"];
        }

        var parts = new List<string> { name };
        if (l.Kilometers.HasValue)
        {
            parts.Add($"{l.Kilometers.Value.ToString("N0", culture)} {_l["Unit:Km"]}");
        }

        var place = l.City ?? l.Governorate;
        if (place != null)
        {
            parts.Add(place);
        }

        var source = d.SourceNames.TryGetValue(l.SourceId, out var s) ? s : "";
        var label = $"{string.Join(" · ", parts)} — {Money(l.Price, culture)} ({source})";
        return html ? $"<a href=\"{E(l.SourceUrl)}\">{E(label)}</a>" : $"{label} {l.SourceUrl}";
    }

    private string DropLine(Listing l, DailyDigest d, CultureInfo culture, bool html) =>
        Line(l, d, culture, html) + " " + E(_l["Digest:WasPrice", Money(l.PreviousPrice, culture)]);

    private string BestLine(BestValue b, DailyDigest d, CultureInfo culture, bool html) =>
        Line(b.Listing, d, culture, html) + " " + E(_l["Digest:BelowMedian",
            b.PercentBelow.ToString("0", culture), Money(b.MedianPrice, culture), b.SampleSize.ToString(culture)]);

    private static string Money(decimal? value, CultureInfo culture) =>
        value.HasValue ? value.Value.ToString("N0", culture) + (culture.TextInfo.IsRightToLeft ? " ج.م" : " EGP") : "—";

    private static string E(string? text) => WebUtility.HtmlEncode(text ?? string.Empty);
}
