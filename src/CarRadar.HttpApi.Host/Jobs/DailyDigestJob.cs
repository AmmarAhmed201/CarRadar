using System.Threading.Tasks;
using CarRadar.Notifications;
using Hangfire;
using Volo.Abp.DependencyInjection;

namespace CarRadar.Jobs;

/// <summary>The 08:30 Cairo digest, as Hangfire calls it.</summary>
public class DailyDigestJob : ITransientDependency
{
    public const string RecurringJobId = "daily-digest";
    public const string CronExpression = "30 8 * * *";

    private readonly DailyDigestSender _sender;

    public DailyDigestJob(DailyDigestSender sender)
    {
        _sender = sender;
    }

    // One message a day: a failure is logged, not retried into duplicates.
    [AutomaticRetry(Attempts = 0)]
    public Task RunAsync() => _sender.SendAsync();
}
