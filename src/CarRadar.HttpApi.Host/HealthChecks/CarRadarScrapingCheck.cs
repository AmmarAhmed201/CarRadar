using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CarRadar.ScrapeRuns;
using CarRadar.Scraping;
using CarRadar.Sources;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Timing;
using Volo.Abp.Uow;

namespace CarRadar.HealthChecks;

/// <summary>
/// Degraded (still HTTP 200) when a scheduled source's last run failed or was blocked, or when it has not run for
/// two days. The API itself keeps working; this only tells you a site needs a look.
/// </summary>
public class CarRadarScrapingCheck : IHealthCheck, ITransientDependency
{
    private static readonly TimeSpan Overdue = TimeSpan.FromDays(2);

    private readonly IRepository<Source, Guid> _sourceRepository;
    private readonly IUnitOfWorkManager _unitOfWorkManager;
    private readonly ScrapingOptions _options;
    private readonly IClock _clock;

    public CarRadarScrapingCheck(
        IRepository<Source, Guid> sourceRepository,
        IUnitOfWorkManager unitOfWorkManager,
        IOptions<ScrapingOptions> options,
        IClock clock)
    {
        _sourceRepository = sourceRepository;
        _unitOfWorkManager = unitOfWorkManager;
        _options = options.Value;
        _clock = clock;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        // Its own unit of work: checks run in parallel (see CarRadarDatabaseCheck).
        using var uow = _unitOfWorkManager.Begin(requiresNew: true, isTransactional: false);
        var scheduled = (await _sourceRepository.GetListAsync(s => s.IsEnabled, cancellationToken: cancellationToken))
            .Where(s => s.Name != SourceNames.Manual && _options.IsAdapterEnabled(s.Name))
            .ToList();

        var problems = new Dictionary<string, object>();
        foreach (var source in scheduled)
        {
            if (source.LastStatus is ScrapeRunStatus.Failed or ScrapeRunStatus.Blocked)
            {
                problems[source.Name] = $"{source.LastStatus}: {source.LastError}";
            }
            else if (source.LastRunAt != null && _clock.Now - source.LastRunAt > Overdue)
            {
                problems[source.Name] = $"no run since {source.LastRunAt:yyyy-MM-dd HH:mm}";
            }
        }

        return problems.Count == 0
            ? HealthCheckResult.Healthy($"{scheduled.Count} scheduled sources, last runs fine.")
            : HealthCheckResult.Degraded($"{problems.Count} of {scheduled.Count} scheduled sources need a look.", data: problems);
    }
}
