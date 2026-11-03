using System;
using System.ComponentModel.DataAnnotations;
using CarRadar.ScrapeRuns;
using Volo.Abp.Application.Dtos;

namespace CarRadar.Sources;

public class SourceDto : EntityDto<Guid>
{
    public string Name { get; set; } = default!;
    public string BaseUrl { get; set; } = default!;
    public bool IsEnabled { get; set; }
    public SourceStrategy Strategy { get; set; }
    public string CronExpression { get; set; } = default!;
    public int MaxPages { get; set; }
    public DateTime? LastRunAt { get; set; }
    public ScrapeRunStatus? LastStatus { get; set; }
    public string? LastError { get; set; }

    /// <summary>False when the adapter's feature flag (Scraping:Adapters:{Name}) is off; the source then never runs.</summary>
    public bool AdapterEnabled { get; set; }
}

public class UpdateSourceDto
{
    public bool IsEnabled { get; set; }

    /// <summary>Standard 5-field cron, read in Africa/Cairo time ("0 6 * * *" = 06:00 every day).</summary>
    [Required]
    [StringLength(SourceConsts.MaxCronExpressionLength)]
    public string CronExpression { get; set; } = default!;

    [Range(1, SourceConsts.MaxPagesLimit)]
    public int MaxPages { get; set; }
}

public class ScrapeRunDto : EntityDto<Guid>
{
    public Guid SourceId { get; set; }
    public string? SourceName { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime? FinishedAt { get; set; }
    public ScrapeRunStatus Status { get; set; }
    public bool TriggeredManually { get; set; }
    public int PagesFetched { get; set; }
    public int ListingsFound { get; set; }
    public int NewCount { get; set; }
    public int UpdatedCount { get; set; }
    public int PriceChangedCount { get; set; }
    public int RemovedCount { get; set; }
    public string? ErrorMessage { get; set; }
}

public class GetScrapeRunsInput : PagedResultRequestDto
{
    public Guid? SourceId { get; set; }
}
