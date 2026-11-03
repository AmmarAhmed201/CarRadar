using System.Threading.Tasks;
using Volo.Abp.DependencyInjection;

namespace CarRadar.Sources;

/// <summary>Keeps one recurring job per enabled source, on the source's cron in Africa/Cairo time.</summary>
public interface ISourceScheduler
{
    /// <summary>Adds or updates the source's recurring job, or removes it when the source is disabled.</summary>
    Task SyncAsync(Source source);

    /// <summary>Brings every source's recurring job in line with the database (run at start-up).</summary>
    Task SyncAllAsync();
}

/// <summary>Used where no scheduler is hosted (tests, DbMigrator). The API host replaces it with the Hangfire one.</summary>
public class NullSourceScheduler : ISourceScheduler, ISingletonDependency
{
    public Task SyncAsync(Source source) => Task.CompletedTask;

    public Task SyncAllAsync() => Task.CompletedTask;
}
