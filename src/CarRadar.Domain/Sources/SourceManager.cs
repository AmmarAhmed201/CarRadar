using System;
using System.Threading.Tasks;
using Cronos;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;

namespace CarRadar.Sources;

public class SourceManager : DomainService
{
    private readonly IRepository<Source, Guid> _sourceRepository;

    public SourceManager(IRepository<Source, Guid> sourceRepository)
    {
        _sourceRepository = sourceRepository;
    }

    public async Task<Source> CreateAsync(
        string name,
        string baseUrl,
        SourceStrategy strategy,
        string? cronExpression = null,
        bool isEnabled = true,
        int maxPages = 20)
    {
        if (await _sourceRepository.AnyAsync(s => s.Name == name))
        {
            throw new BusinessException(CarRadarDomainErrorCodes.DuplicateSourceName).WithData("Name", name);
        }

        var cron = cronExpression ?? SourceConsts.DefaultCronExpression;
        EnsureValidCron(cron);

        return new Source(GuidGenerator.Create(), name, baseUrl, strategy, cron, isEnabled, maxPages);
    }

    public Task ChangeScheduleAsync(Source source, string cronExpression)
    {
        EnsureValidCron(cronExpression);
        source.SetCronExpression(cronExpression);
        return Task.CompletedTask;
    }

    public static bool IsValidCron(string? cronExpression)
    {
        if (string.IsNullOrWhiteSpace(cronExpression))
        {
            return false;
        }

        try
        {
            CronExpression.Parse(cronExpression, CronFormat.Standard);
            return true;
        }
        catch (CronFormatException)
        {
            return false;
        }
    }

    private static void EnsureValidCron(string cronExpression)
    {
        if (!IsValidCron(cronExpression))
        {
            throw new BusinessException(CarRadarDomainErrorCodes.InvalidCronExpression).WithData("Cron", cronExpression);
        }
    }
}
