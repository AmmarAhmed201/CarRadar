using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CarRadar.Listings;
using CarRadar.Permissions;
using CarRadar.Settings;
using CarRadar.Sources;
using CarRadar.Timing;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Settings;

namespace CarRadar.Dashboard;

[Authorize(CarRadarPermissions.Dashboard)]
public class DashboardAppService : CarRadarAppService, IDashboardAppService
{
    private const int Days = 30;
    private const decimal BandSize = 100_000m;
    private const decimal BandCeiling = 2_000_000m;

    private readonly IRepository<Listing, Guid> _listingRepository;
    private readonly IRepository<Source, Guid> _sourceRepository;
    private readonly BestValueFinder _bestValueFinder;

    public DashboardAppService(
        IRepository<Listing, Guid> listingRepository,
        IRepository<Source, Guid> sourceRepository,
        BestValueFinder bestValueFinder)
    {
        _listingRepository = listingRepository;
        _sourceRepository = sourceRepository;
        _bestValueFinder = bestValueFinder;
    }

    public async Task<DashboardDto> GetAsync()
    {
        var budget = await SettingProvider.GetAsync(CarRadarSettings.BudgetMaxEgp, CarRadarSettings.BudgetMaxEgpDefault);
        var threshold = await SettingProvider.GetAsync(CarRadarSettings.BestValueThresholdPercent, 15m);
        var now = Clock.Now;
        var dayAgo = now.AddDays(-1);
        var weekAgo = now.AddDays(-7);
        var monthAgo = now.AddDays(-Days - 1);

        var all = await _listingRepository.GetQueryableAsync();
        var active = all.Where(l => l.Status == ListingStatus.Active);

        // One light row per active ad is enough for every count and chart below.
        var rows = await AsyncExecuter.ToListAsync(active.Select(l => new { l.SourceId, l.Make, l.Model, l.Price, l.FirstSeenAt, l.PriceChangedAt, l.PreviousPrice }));
        var recentFirstSeen = await AsyncExecuter.ToListAsync(all.Where(l => l.FirstSeenAt >= monthAgo).Select(l => l.FirstSeenAt));

        var sources = await _sourceRepository.GetListAsync();
        var sourceNames = sources.ToDictionary(s => s.Id, s => s.Name);

        var drops = await AsyncExecuter.ToListAsync(active
            .Where(l => l.PreviousPrice != null && l.Price < l.PreviousPrice && l.PriceChangedAt >= weekAgo)
            .OrderByDescending(l => l.PriceChangedAt)
            .Take(10));

        var bestValues = await _bestValueFinder.FindAsync(threshold, budget, take: 10);

        return new DashboardDto
        {
            Budget = budget,
            BestValueThresholdPercent = threshold,
            ActiveCount = rows.Count,
            WithinBudgetCount = rows.Count(r => r.Price <= budget),
            NewLast24Hours = rows.Count(r => r.FirstSeenAt >= dayAgo),
            NewLast7Days = rows.Count(r => r.FirstSeenAt >= weekAgo),
            PriceDropsLast7Days = rows.Count(r => r.PriceChangedAt >= weekAgo && r.PreviousPrice != null && r.Price < r.PreviousPrice),
            RemovedLast7Days = await AsyncExecuter.CountAsync(all.Where(l => l.Status == ListingStatus.Removed && l.RemovedAt >= weekAgo)),
            NewPerDay = NewPerDay(recentFirstSeen, CairoTime.ToCairo(now).Date),
            PriceBands = PriceBands(rows.Where(r => r.Price.HasValue).Select(r => r.Price!.Value)),
            Sources = sources
                .Where(s => s.Name != SourceNames.Manual || rows.Any(r => r.SourceId == s.Id))
                .OrderBy(s => s.Name)
                .Select(s => new SourceSummaryDto
                {
                    Id = s.Id,
                    Name = s.Name,
                    IsEnabled = s.IsEnabled,
                    ActiveCount = rows.Count(r => r.SourceId == s.Id),
                    NewLast7Days = rows.Count(r => r.SourceId == s.Id && r.FirstSeenAt >= weekAgo),
                    LastRunAt = s.LastRunAt,
                    LastStatus = s.LastStatus,
                    LastError = s.LastError
                })
                .ToList(),
            TopModelsWithinBudget = rows
                .Where(r => r.Price <= budget && r.Make != null && r.Model != null)
                .GroupBy(r => (r.Make, r.Model))
                .Select(g => new ModelSummaryDto
                {
                    Make = g.Key.Make!,
                    Model = g.Key.Model!,
                    Count = g.Count(),
                    MedianPrice = BestValueFinder.Median(g.Select(r => r.Price!.Value).OrderBy(p => p).ToList())
                })
                .OrderByDescending(m => m.Count)
                .ThenBy(m => m.MedianPrice)
                .Take(10)
                .ToList(),
            RecentPriceDrops = drops.Select(l => ToDto(l, sourceNames)).ToList(),
            BestValues = bestValues.Select(b => new BestValueDto
            {
                Listing = ToDto(b.Listing, sourceNames),
                MedianPrice = b.MedianPrice,
                SampleSize = b.SampleSize,
                PercentBelow = b.PercentBelow,
                IsSuspicious = b.IsSuspicious
            }).ToList()
        };
    }

    private static List<DayCountDto> NewPerDay(IEnumerable<DateTime> firstSeen, DateTime today)
    {
        var counts = firstSeen.GroupBy(t => CairoTime.ToCairo(t).Date).ToDictionary(g => g.Key, g => g.Count());
        return Enumerable.Range(0, Days)
            .Select(i => today.AddDays(i - Days + 1))
            .Select(day => new DayCountDto { Date = day, Count = counts.GetValueOrDefault(day) })
            .ToList();
    }

    private static List<PriceBandDto> PriceBands(IEnumerable<decimal> prices)
    {
        var bands = new List<PriceBandDto>();
        for (var from = 0m; from < BandCeiling; from += BandSize)
        {
            bands.Add(new PriceBandDto { From = from, To = from + BandSize });
        }

        bands.Add(new PriceBandDto { From = BandCeiling });
        foreach (var price in prices)
        {
            var index = price >= BandCeiling ? bands.Count - 1 : (int)(price / BandSize);
            bands[index].Count++;
        }

        return bands;
    }

    private ListingDto ToDto(Listing listing, IReadOnlyDictionary<Guid, string> sourceNames)
    {
        var dto = ObjectMapper.Map<Listing, ListingDto>(listing);
        dto.SourceName = sourceNames.GetValueOrDefault(listing.SourceId);
        return dto;
    }
}
