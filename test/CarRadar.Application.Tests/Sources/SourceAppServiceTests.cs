using System;
using System.Linq;
using System.Threading.Tasks;
using CarRadar.ScrapeRuns;
using Shouldly;
using Volo.Abp;
using Volo.Abp.BackgroundJobs;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Modularity;
using Xunit;

namespace CarRadar.Sources;

public abstract class SourceAppServiceTests<TStartupModule> : CarRadarApplicationTestBase<TStartupModule>
    where TStartupModule : IAbpModule
{
    private readonly ISourceAppService _service;

    protected SourceAppServiceTests()
    {
        _service = GetRequiredService<ISourceAppService>();
    }

    private async Task<SourceDto> BiddexAsync() =>
        (await _service.GetListAsync()).Items.Single(s => s.Name == SourceNames.Biddex);

    [Fact]
    public async Task Lists_the_seeded_sources_with_their_feature_flags()
    {
        var sources = (await _service.GetListAsync()).Items;

        sources.Count.ShouldBe(6);
        sources.Single(s => s.Name == SourceNames.Biddex).AdapterEnabled.ShouldBeTrue();
        sources.Single(s => s.Name == SourceNames.CarSemsar).AdapterEnabled.ShouldBeFalse();
    }

    [Fact]
    public async Task Changes_schedule_pages_and_state()
    {
        var biddex = await BiddexAsync();

        var updated = await _service.UpdateAsync(biddex.Id, new UpdateSourceDto { IsEnabled = false, CronExpression = "30 5 * * *", MaxPages = 70 });

        updated.IsEnabled.ShouldBeFalse();
        updated.CronExpression.ShouldBe("30 5 * * *");
        updated.MaxPages.ShouldBe(70);
    }

    [Fact]
    public async Task Rejects_a_bad_cron_expression()
    {
        var biddex = await BiddexAsync();

        var ex = await Should.ThrowAsync<BusinessException>(() =>
            _service.UpdateAsync(biddex.Id, new UpdateSourceDto { IsEnabled = true, CronExpression = "every morning", MaxPages = 20 }));

        ex.Code.ShouldBe(CarRadarDomainErrorCodes.InvalidCronExpression);
    }

    [Fact]
    public async Task Run_now_queues_a_manual_run()
    {
        var biddex = await BiddexAsync();

        await _service.RunNowAsync(biddex.Id);

        var jobs = await WithUnitOfWorkAsync(() => GetRequiredService<IRepository<BackgroundJobRecord, Guid>>().GetListAsync());
        var job = jobs.ShouldHaveSingleItem();
        job.JobName.ShouldBe("CarRadar.ScrapeSource");
        job.JobArgs.ShouldContain(biddex.Id.ToString());
        job.JobArgs.ShouldContain("\"triggeredManually\":true", Case.Insensitive);
    }

    [Fact]
    public async Task Lists_runs_newest_first_with_the_source_name()
    {
        var biddex = await BiddexAsync();
        await WithUnitOfWorkAsync(async () =>
        {
            var runs = GetRequiredService<IRepository<ScrapeRun, Guid>>();
            await runs.InsertAsync(new ScrapeRun(Guid.NewGuid(), biddex.Id, new DateTime(2026, 11, 1, 6, 0, 0), false));
            await runs.InsertAsync(new ScrapeRun(Guid.NewGuid(), biddex.Id, new DateTime(2026, 11, 2, 6, 0, 0), true));
        });

        var page = await _service.GetRunsAsync(new GetScrapeRunsInput { SourceId = biddex.Id });

        page.TotalCount.ShouldBe(2);
        page.Items[0].StartedAt.Day.ShouldBe(2);
        page.Items.ShouldAllBe(r => r.SourceName == SourceNames.Biddex);
    }
}
