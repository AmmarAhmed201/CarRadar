using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CarRadar.Permissions;
using CarRadar.ScrapeRuns;
using CarRadar.Scraping;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Volo.Abp.Application.Dtos;
using Volo.Abp.BackgroundJobs;
using Volo.Abp.Domain.Repositories;

namespace CarRadar.Sources;

[Authorize(CarRadarPermissions.Sources.Manage)]
public class SourceAppService : CarRadarAppService, ISourceAppService
{
    private readonly IRepository<Source, Guid> _sourceRepository;
    private readonly IRepository<ScrapeRun, Guid> _runRepository;
    private readonly SourceManager _sourceManager;
    private readonly ISourceScheduler _scheduler;
    private readonly IBackgroundJobManager _backgroundJobManager;
    private readonly ScrapingOptions _scrapingOptions;

    public SourceAppService(
        IRepository<Source, Guid> sourceRepository,
        IRepository<ScrapeRun, Guid> runRepository,
        SourceManager sourceManager,
        ISourceScheduler scheduler,
        IBackgroundJobManager backgroundJobManager,
        IOptions<ScrapingOptions> scrapingOptions)
    {
        _sourceRepository = sourceRepository;
        _runRepository = runRepository;
        _sourceManager = sourceManager;
        _scheduler = scheduler;
        _backgroundJobManager = backgroundJobManager;
        _scrapingOptions = scrapingOptions.Value;
    }

    public async Task<ListResultDto<SourceDto>> GetListAsync()
    {
        var sources = await _sourceRepository.GetListAsync();
        return new ListResultDto<SourceDto>(sources.OrderBy(s => s.Name).Select(ToDto).ToList());
    }

    public async Task<SourceDto> UpdateAsync(Guid id, UpdateSourceDto input)
    {
        var source = await _sourceRepository.GetAsync(id);

        await _sourceManager.ChangeScheduleAsync(source, input.CronExpression.Trim());
        source.SetMaxPages(input.MaxPages);
        if (input.IsEnabled)
        {
            source.Enable();
        }
        else
        {
            source.Disable();
        }

        await _sourceRepository.UpdateAsync(source, autoSave: true);
        await _scheduler.SyncAsync(source);
        return ToDto(source);
    }

    public async Task RunNowAsync(Guid id)
    {
        var source = await _sourceRepository.GetAsync(id);
        await _backgroundJobManager.EnqueueAsync(new ScrapeSourceArgs { SourceId = source.Id, TriggeredManually = true });
    }

    public async Task<PagedResultDto<ScrapeRunDto>> GetRunsAsync(GetScrapeRunsInput input)
    {
        var query = (await _runRepository.GetQueryableAsync())
            .WhereIf(input.SourceId.HasValue, r => r.SourceId == input.SourceId);

        var total = await AsyncExecuter.CountAsync(query);
        var runs = await AsyncExecuter.ToListAsync(query
            .OrderByDescending(r => r.StartedAt)
            .Skip(input.SkipCount)
            .Take(input.MaxResultCount));

        var names = (await _sourceRepository.GetListAsync()).ToDictionary(s => s.Id, s => s.Name);
        var items = new List<ScrapeRunDto>(runs.Count);
        foreach (var run in runs)
        {
            var dto = ObjectMapper.Map<ScrapeRun, ScrapeRunDto>(run);
            dto.SourceName = names.GetValueOrDefault(run.SourceId);
            items.Add(dto);
        }

        return new PagedResultDto<ScrapeRunDto>(total, items);
    }

    private SourceDto ToDto(Source source)
    {
        var dto = ObjectMapper.Map<Source, SourceDto>(source);
        dto.AdapterEnabled = _scrapingOptions.IsAdapterEnabled(source.Name);
        return dto;
    }
}
