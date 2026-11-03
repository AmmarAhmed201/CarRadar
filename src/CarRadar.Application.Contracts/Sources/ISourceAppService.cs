using System;
using System.Threading.Tasks;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;

namespace CarRadar.Sources;

/// <summary>Sources admin: schedules, on/off, "Run now" and the run log. Needs CarRadar.Sources.Manage.</summary>
public interface ISourceAppService : IApplicationService
{
    Task<ListResultDto<SourceDto>> GetListAsync();

    Task<SourceDto> UpdateAsync(Guid id, UpdateSourceDto input);

    /// <summary>Queues a run of the source now, even if it is disabled. The result shows up in the run log.</summary>
    Task RunNowAsync(Guid id);

    Task<PagedResultDto<ScrapeRunDto>> GetRunsAsync(GetScrapeRunsInput input);
}
