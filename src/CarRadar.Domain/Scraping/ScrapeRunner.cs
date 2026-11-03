using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CarRadar.Listings;
using CarRadar.Normalization;
using CarRadar.ScrapeRuns;
using CarRadar.Settings;
using CarRadar.Sources;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;
using Volo.Abp.Settings;
using Volo.Abp.Uow;

namespace CarRadar.Scraping;

/// <summary>
/// Runs one source end to end: opens a <see cref="ScrapeRun"/>, calls the adapter, normalizes what it read,
/// upserts listings and price history, and retires ads only after a complete run.
/// </summary>
public class ScrapeRunner : DomainService
{
    private readonly IRepository<Source, Guid> _sourceRepository;
    private readonly IRepository<ScrapeRun, Guid> _runRepository;
    private readonly IEnumerable<IListingSourceAdapter> _adapters;
    private readonly IListingNormalizer _normalizer;
    private readonly ListingManager _listingManager;
    private readonly IUnitOfWorkManager _unitOfWorkManager;
    private readonly ISettingProvider _settingProvider;
    private readonly ScrapingOptions _options;

    public ScrapeRunner(
        IRepository<Source, Guid> sourceRepository,
        IRepository<ScrapeRun, Guid> runRepository,
        IEnumerable<IListingSourceAdapter> adapters,
        IListingNormalizer normalizer,
        ListingManager listingManager,
        IUnitOfWorkManager unitOfWorkManager,
        ISettingProvider settingProvider,
        IOptions<ScrapingOptions> options)
    {
        _sourceRepository = sourceRepository;
        _runRepository = runRepository;
        _adapters = adapters;
        _normalizer = normalizer;
        _listingManager = listingManager;
        _unitOfWorkManager = unitOfWorkManager;
        _settingProvider = settingProvider;
        _options = options.Value;
    }

    /// <returns>The finished run, or null when nothing was started (source disabled, or a run is already going).</returns>
    public async Task<ScrapeRun?> RunAsync(Guid sourceId, bool triggeredManually, CancellationToken cancellationToken = default)
    {
        var (source, runId) = await OpenRunAsync(sourceId, triggeredManually);
        if (runId == null)
        {
            return null;
        }

        var adapter = _adapters.FirstOrDefault(a => string.Equals(a.SourceName, source.Name, StringComparison.OrdinalIgnoreCase));
        if (adapter == null)
        {
            return await FailAsync(runId.Value, ScrapeRunStatus.Failed, $"There is no adapter for the source '{source.Name}'.");
        }

        if (!_options.IsAdapterEnabled(source.Name))
        {
            return await FailAsync(runId.Value, ScrapeRunStatus.Failed,
                $"The {source.Name} adapter is switched off (Scraping:Adapters:{source.Name} in appsettings).");
        }

        var sourceOptions = new SourceOptions
        {
            SourceName = source.Name,
            BaseUrl = source.BaseUrl,
            Strategy = source.Strategy,
            MaxPages = source.MaxPages
        };
        var progress = sourceOptions.Progress;

        IReadOnlyList<RawListing> rawListings;
        try
        {
            rawListings = await adapter.FetchAsync(sourceOptions, cancellationToken);
        }
        catch (SourceBlockedException ex)
        {
            Logger.LogWarning("{Source} refused access: {Reason}", source.Name, ex.Message);
            return await FailAsync(runId.Value, ScrapeRunStatus.Blocked, ex.Message, progress.PagesFetched);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return await FailAsync(runId.Value, ScrapeRunStatus.Cancelled, "The run was cancelled.", progress.PagesFetched);
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "{Source} adapter failed", source.Name);
            return await FailAsync(runId.Value, ScrapeRunStatus.Failed, $"{ex.GetType().Name}: {ex.Message}", progress.PagesFetched);
        }

        try
        {
            return await SaveAsync(runId.Value, source.Id, rawListings, progress);
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Saving the {Source} run failed", source.Name);
            return await FailAsync(runId.Value, ScrapeRunStatus.Failed, $"Saving failed: {ex.GetType().Name}: {ex.Message}", progress.PagesFetched);
        }
    }

    private async Task<(Source Source, Guid? RunId)> OpenRunAsync(Guid sourceId, bool triggeredManually)
    {
        using var uow = _unitOfWorkManager.Begin(requiresNew: true, isTransactional: true);

        var source = await _sourceRepository.GetAsync(sourceId);
        if (!source.IsEnabled && !triggeredManually)
        {
            return (source, null);
        }

        // A run left Running by a stopped process would block the source forever; close it first.
        var staleBefore = Clock.Now - _options.StaleRunAfter;
        var running = await _runRepository.GetListAsync(r => r.SourceId == sourceId && r.Status == ScrapeRunStatus.Running);
        foreach (var stale in running.Where(r => r.StartedAt < staleBefore))
        {
            stale.Fail(Clock.Now, ScrapeRunStatus.Failed, "The run never finished (the server stopped while it was running).", stale.PagesFetched);
        }

        if (running.Any(r => r.StartedAt >= staleBefore))
        {
            Logger.LogInformation("{Source} already has a run in progress; skipping", source.Name);
            await uow.CompleteAsync();
            return (source, null);
        }

        var run = new ScrapeRun(GuidGenerator.Create(), sourceId, Clock.Now, triggeredManually);
        await _runRepository.InsertAsync(run);
        await uow.CompleteAsync();
        return (source, run.Id);
    }

    private async Task<ScrapeRun> SaveAsync(Guid runId, Guid sourceId, IReadOnlyList<RawListing> rawListings, ScrapeProgress progress)
    {
        var snapshots = new List<ListingSnapshot>(rawListings.Count);
        foreach (var raw in rawListings)
        {
            var snapshot = await _normalizer.NormalizeAsync(raw);
            if (snapshot == null)
            {
                progress.AddPageError(raw.SourceUrl, "the ad has no usable link, so it was skipped");
                continue;
            }

            snapshots.Add(snapshot);
        }

        if (snapshots.Count == 0)
        {
            // An empty result is far more often a changed page layout or a block than a site with no cars.
            // It never counts as "everything was sold".
            var reason = progress.BlockedReason
                         ?? progress.PageErrors.FirstOrDefault()
                         ?? "No listings were found. The page layout may have changed.";
            var status = progress.BlockedReason != null ? ScrapeRunStatus.Blocked : ScrapeRunStatus.Failed;
            return await FailAsync(runId, status, reason, progress.PagesFetched);
        }

        using var uow = _unitOfWorkManager.Begin(requiresNew: true, isTransactional: true);

        var result = await _listingManager.UpsertAsync(sourceId, snapshots, Clock.Now);

        var run = await _runRepository.GetAsync(runId);
        var complete = progress.ReachedEnd && progress.BlockedReason == null;
        var removed = 0;
        if (complete)
        {
            var threshold = await _settingProvider.GetAsync(CarRadarSettings.MissedRunsBeforeRemoved, ListingConsts.DefaultMissedRunsBeforeRemoved);
            var listed = progress.UnreadListingUrls
                .Select(UrlNormalizer.Normalize)
                .Where(u => u != null)
                .Select(u => UrlNormalizer.Hash(u!))
                .ToHashSet(StringComparer.Ordinal);
            removed = await _listingManager.MarkUnseenAsync(sourceId, run.StartedAt, threshold, Clock.Now, listed);
        }

        run.Complete(Clock.Now, progress.PagesFetched, result.Found, result.New, result.Updated, result.PriceChanged, removed,
            Describe(progress, complete));
        await _runRepository.UpdateAsync(run);

        var source = await _sourceRepository.GetAsync(sourceId);
        source.RecordRun(Clock.Now, run.Status, run.ErrorMessage);
        await _sourceRepository.UpdateAsync(source);

        await uow.CompleteAsync();
        return run;
    }

    private async Task<ScrapeRun> FailAsync(Guid runId, ScrapeRunStatus status, string message, int pagesFetched = 0)
    {
        using var uow = _unitOfWorkManager.Begin(requiresNew: true, isTransactional: true);

        var run = await _runRepository.GetAsync(runId);
        run.Fail(Clock.Now, status, message, pagesFetched);
        await _runRepository.UpdateAsync(run);

        var source = await _sourceRepository.GetAsync(run.SourceId);
        source.RecordRun(Clock.Now, status, run.ErrorMessage);
        await _sourceRepository.UpdateAsync(source);

        await uow.CompleteAsync();
        return run;
    }

    /// <summary>Null for a clean, complete run; otherwise what kept it from being one.</summary>
    private static string? Describe(ScrapeProgress progress, bool complete)
    {
        var notes = new List<string>();
        if (progress.BlockedReason != null)
        {
            notes.Add($"Stopped early, the site refused access: {progress.BlockedReason}");
        }
        else if (!progress.ReachedEnd)
        {
            notes.Add("Stopped before the last result page (MaxPages or a failed page), so no ads were counted as missed.");
        }

        if (progress.PageErrors.Count > 0)
        {
            notes.Add($"{progress.PageErrors.Count} page(s) failed, e.g. {string.Join(" ; ", progress.PageErrors.Take(3))}");
        }

        return notes.Count == 0 && complete ? null : string.Join(" ", notes);
    }
}
