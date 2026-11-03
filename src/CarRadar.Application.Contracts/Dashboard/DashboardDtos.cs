using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using CarRadar.Listings;
using CarRadar.ScrapeRuns;
using Volo.Abp.Application.Services;

namespace CarRadar.Dashboard;

public interface IDashboardAppService : IApplicationService
{
    Task<DashboardDto> GetAsync();
}

public class DashboardDto
{
    public decimal Budget { get; set; }
    public decimal BestValueThresholdPercent { get; set; }
    public int ActiveCount { get; set; }
    public int WithinBudgetCount { get; set; }
    public int NewLast24Hours { get; set; }
    public int NewLast7Days { get; set; }
    public int PriceDropsLast7Days { get; set; }
    public int RemovedLast7Days { get; set; }

    /// <summary>New ads per day for the last 30 days, Cairo dates, oldest first (days with none included as 0).</summary>
    public List<DayCountDto> NewPerDay { get; set; } = new();

    /// <summary>Active ads with a price, in 100k EGP bands up to 2M, then one band above.</summary>
    public List<PriceBandDto> PriceBands { get; set; } = new();

    public List<SourceSummaryDto> Sources { get; set; } = new();

    /// <summary>The most listed make/model pairs within the budget, with their median price.</summary>
    public List<ModelSummaryDto> TopModelsWithinBudget { get; set; } = new();

    public List<ListingDto> RecentPriceDrops { get; set; } = new();
    public List<BestValueDto> BestValues { get; set; } = new();
}

public class DayCountDto
{
    public DateTime Date { get; set; }
    public int Count { get; set; }
}

public class PriceBandDto
{
    public decimal From { get; set; }

    /// <summary>Null for the open-ended top band.</summary>
    public decimal? To { get; set; }

    public int Count { get; set; }
}

public class SourceSummaryDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = default!;
    public bool IsEnabled { get; set; }
    public int ActiveCount { get; set; }
    public int NewLast7Days { get; set; }
    public DateTime? LastRunAt { get; set; }
    public ScrapeRunStatus? LastStatus { get; set; }
    public string? LastError { get; set; }
}

public class ModelSummaryDto
{
    public string Make { get; set; } = default!;
    public string Model { get; set; } = default!;
    public int Count { get; set; }
    public decimal MedianPrice { get; set; }
}

public class BestValueDto
{
    public ListingDto Listing { get; set; } = default!;
    public decimal MedianPrice { get; set; }
    public int SampleSize { get; set; }
    public decimal PercentBelow { get; set; }

    /// <summary>So far below the median that a typo, a down payment or damage is more likely than a bargain.</summary>
    public bool IsSuspicious { get; set; }
}
