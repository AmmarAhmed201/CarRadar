using System;
using System.Threading;
using System.Threading.Tasks;
using CarRadar.Sources;
using Hangfire;
using Microsoft.Extensions.Options;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;

namespace CarRadar.Scraping.Scheduling;

/// <summary>The daily run of one source, as Hangfire calls it.</summary>
public class ScrapeRecurringJob : ITransientDependency
{
    private readonly ScrapeRunner _runner;

    public ScrapeRecurringJob(ScrapeRunner runner)
    {
        _runner = runner;
    }

    // A failed run is recorded as a ScrapeRun; retrying it at once would just hit the site again.
    [AutomaticRetry(Attempts = 0)]
    public Task RunAsync(Guid sourceId, CancellationToken cancellationToken) =>
        _runner.RunAsync(sourceId, triggeredManually: false, cancellationToken);
}

[Dependency(ReplaceServices = true)]
[ExposeServices(typeof(ISourceScheduler))]
public class HangfireSourceScheduler : ISourceScheduler, ITransientDependency
{
    private readonly IRecurringJobManager _recurringJobs;
    private readonly IRepository<Source, Guid> _sourceRepository;
    private readonly ScrapingOptions _options;

    public HangfireSourceScheduler(
        IRecurringJobManager recurringJobs,
        IRepository<Source, Guid> sourceRepository,
        IOptions<ScrapingOptions> options)
    {
        _recurringJobs = recurringJobs;
        _sourceRepository = sourceRepository;
        _options = options.Value;
    }

    public static string JobId(Source source) => "scrape-" + source.Name.ToLowerInvariant();

    public Task SyncAsync(Source source)
    {
        var jobId = JobId(source);
        var schedule = source.Name != SourceNames.Manual && source.IsEnabled && _options.IsAdapterEnabled(source.Name);
        if (schedule)
        {
            _recurringJobs.AddOrUpdate<ScrapeRecurringJob>(
                jobId,
                job => job.RunAsync(source.Id, CancellationToken.None),
                source.CronExpression,
                new RecurringJobOptions { TimeZone = CairoTime.Zone });
        }
        else
        {
            _recurringJobs.RemoveIfExists(jobId);
        }

        return Task.CompletedTask;
    }

    public async Task SyncAllAsync()
    {
        foreach (var source in await _sourceRepository.GetListAsync())
        {
            await SyncAsync(source);
        }
    }
}

public static class CairoTime
{
    /// <summary>Africa/Cairo, with the Windows id as a fallback for hosts without ICU time-zone data.</summary>
    public static TimeZoneInfo Zone { get; } = Find();

    private static TimeZoneInfo Find()
    {
        foreach (var id in new[] { SourceConsts.CairoTimeZoneId, "Egypt Standard Time" })
        {
            if (TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone))
            {
                return zone;
            }
        }

        throw new TimeZoneNotFoundException($"Neither {SourceConsts.CairoTimeZoneId} nor 'Egypt Standard Time' is installed on this machine.");
    }
}
