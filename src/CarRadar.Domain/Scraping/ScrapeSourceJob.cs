using System;
using System.Threading.Tasks;
using Volo.Abp.BackgroundJobs;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Threading;

namespace CarRadar.Scraping;

[BackgroundJobName("CarRadar.ScrapeSource")]
public class ScrapeSourceArgs
{
    public Guid SourceId { get; set; }
    public bool TriggeredManually { get; set; }
}

/// <summary>A one-off run of a source, queued by the "Run now" button.</summary>
public class ScrapeSourceJob : AsyncBackgroundJob<ScrapeSourceArgs>, ITransientDependency
{
    private readonly ScrapeRunner _runner;
    private readonly ICancellationTokenProvider _cancellationTokenProvider;

    public ScrapeSourceJob(ScrapeRunner runner, ICancellationTokenProvider cancellationTokenProvider)
    {
        _runner = runner;
        _cancellationTokenProvider = cancellationTokenProvider;
    }

    public override Task ExecuteAsync(ScrapeSourceArgs args) =>
        _runner.RunAsync(args.SourceId, args.TriggeredManually, _cancellationTokenProvider.Token);
}
