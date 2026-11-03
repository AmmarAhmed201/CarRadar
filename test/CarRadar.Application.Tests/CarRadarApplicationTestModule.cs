using CarRadar.Notifications;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Volo.Abp.Emailing;
using Volo.Abp.Modularity;

namespace CarRadar;

[DependsOn(
    typeof(CarRadarApplicationModule),
    typeof(CarRadarDomainTestModule)
)]
public class CarRadarApplicationTestModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        // Digest tests read what would have been mailed.
        context.Services.Replace(ServiceDescriptor.Singleton<IEmailSender, CapturingEmailSender>());
    }
}
