using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;
using CarRadar.ScrapeRuns;

namespace CarRadar.Sources;

/// <summary>A marketplace we collect listings from. Adapters are matched to a source by <see cref="Name"/>.</summary>
public class Source : FullAuditedAggregateRoot<Guid>
{
    public string Name { get; private set; } = default!;
    public string BaseUrl { get; private set; } = default!;
    public bool IsEnabled { get; private set; }
    public SourceStrategy Strategy { get; private set; }

    /// <summary>Five-field cron, evaluated in the Africa/Cairo time zone.</summary>
    public string CronExpression { get; private set; } = default!;

    /// <summary>Upper bound on result pages per run, so a run stays polite and finite.</summary>
    public int MaxPages { get; private set; }

    public DateTime? LastRunAt { get; private set; }
    public ScrapeRunStatus? LastStatus { get; private set; }
    public string? LastError { get; private set; }

    protected Source()
    {
    }

    internal Source(
        Guid id,
        string name,
        string baseUrl,
        SourceStrategy strategy,
        string cronExpression,
        bool isEnabled,
        int maxPages)
        : base(id)
    {
        Name = Check.NotNullOrWhiteSpace(name, nameof(name), SourceConsts.MaxNameLength);
        SetBaseUrl(baseUrl);
        Strategy = strategy;
        SetCronExpression(cronExpression);
        IsEnabled = isEnabled;
        SetMaxPages(maxPages);
    }

    public void SetBaseUrl(string baseUrl)
    {
        BaseUrl = Check.NotNullOrWhiteSpace(baseUrl, nameof(baseUrl), SourceConsts.MaxBaseUrlLength);
    }

    public void SetStrategy(SourceStrategy strategy) => Strategy = strategy;

    public void Enable() => IsEnabled = true;

    public void Disable() => IsEnabled = false;

    public void SetMaxPages(int maxPages)
    {
        MaxPages = Check.Range(maxPages, nameof(maxPages), 1, SourceConsts.MaxPagesLimit);
    }

    /// <summary>Use <see cref="SourceManager.ChangeScheduleAsync"/> so the expression is validated.</summary>
    internal void SetCronExpression(string cronExpression)
    {
        CronExpression = Check.NotNullOrWhiteSpace(cronExpression, nameof(cronExpression), SourceConsts.MaxCronExpressionLength);
    }

    public void RecordRun(DateTime finishedAt, ScrapeRunStatus status, string? error)
    {
        LastRunAt = finishedAt;
        LastStatus = status;
        LastError = error?.Length > SourceConsts.MaxLastErrorLength
            ? error[..SourceConsts.MaxLastErrorLength]
            : error;
    }
}
