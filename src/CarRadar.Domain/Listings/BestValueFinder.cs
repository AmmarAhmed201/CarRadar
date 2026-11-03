using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;

namespace CarRadar.Listings;

/// <summary>
/// An active ad priced at least <c>thresholdPercent</c> below the median asking price of the same make, model and
/// year across all sources. A comparison needs <see cref="MinSampleSize"/> priced ads in the group; with fewer
/// there is no fair median and nothing is flagged. Ads more than <see cref="SuspiciousPercent"/> below are still
/// listed but marked suspicious: a typo, a down payment or a damaged car is more likely than a bargain.
/// </summary>
public class BestValueFinder : DomainService
{
    public const int MinSampleSize = 5;
    public const decimal SuspiciousPercent = 50m;

    private readonly IRepository<Listing, Guid> _listingRepository;

    public BestValueFinder(IRepository<Listing, Guid> listingRepository)
    {
        _listingRepository = listingRepository;
    }

    /// <param name="maxPrice">Only ads at or under this price are returned (the medians still use every ad).</param>
    /// <param name="governorateIds">Only ads in these governorates are returned; empty means all.</param>
    public async Task<List<BestValue>> FindAsync(decimal thresholdPercent, decimal? maxPrice = null,
        IReadOnlyCollection<int>? governorateIds = null, int take = 20)
    {
        var query = (await _listingRepository.GetQueryableAsync())
            .Where(l => l.Status == ListingStatus.Active && l.Price != null && l.Make != null && l.Model != null && l.Year != null)
            .Select(l => new { l.Id, l.Make, l.Model, l.Year, l.Price, l.GovernorateId });
        var rows = await AsyncExecuter.ToListAsync(query);

        var candidates = new List<(Guid Id, decimal Median, int Sample, decimal Below)>();
        foreach (var group in rows.GroupBy(r => (Make: r.Make!.ToLowerInvariant(), Model: r.Model!.ToLowerInvariant(), r.Year)))
        {
            var prices = group.Select(r => r.Price!.Value).OrderBy(p => p).ToList();
            if (prices.Count < MinSampleSize)
            {
                continue;
            }

            var median = Median(prices);
            foreach (var row in group)
            {
                var price = row.Price!.Value;
                var below = Math.Round((median - price) / median * 100m, 1);
                if (below < thresholdPercent
                    || (maxPrice.HasValue && price > maxPrice.Value)
                    || (governorateIds is { Count: > 0 } && (row.GovernorateId == null || !governorateIds.Contains(row.GovernorateId.Value))))
                {
                    continue;
                }

                candidates.Add((row.Id, median, prices.Count, below));
            }
        }

        // Plausible bargains first, the suspicious ones after; biggest discount first within each.
        var chosen = candidates
            .OrderBy(c => c.Below > SuspiciousPercent)
            .ThenByDescending(c => c.Below)
            .Take(take)
            .ToList();

        var ids = chosen.Select(c => c.Id).ToList();
        var listings = (await _listingRepository.GetListAsync(l => ids.Contains(l.Id))).ToDictionary(l => l.Id);

        return chosen
            .Where(c => listings.ContainsKey(c.Id))
            .Select(c => new BestValue(listings[c.Id], c.Median, c.Sample, c.Below, c.Below > SuspiciousPercent))
            .ToList();
    }

    public static decimal Median(IReadOnlyList<decimal> sorted) =>
        sorted.Count % 2 == 1
            ? sorted[sorted.Count / 2]
            : (sorted[sorted.Count / 2 - 1] + sorted[sorted.Count / 2]) / 2m;
}

/// <param name="MedianPrice">Median asking price of the same make/model/year.</param>
/// <param name="SampleSize">How many priced ads that median comes from.</param>
/// <param name="PercentBelow">How far under the median this ad is, in percent.</param>
public sealed record BestValue(Listing Listing, decimal MedianPrice, int SampleSize, decimal PercentBelow, bool IsSuspicious);
