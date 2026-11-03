using CarRadar.Scraping;
using CarRadar.Sources;
using Microsoft.Extensions.DependencyInjection;
using Volo.Abp.Modularity;

namespace CarRadar;

[DependsOn(
    typeof(CarRadarDomainModule),
    typeof(CarRadarTestBaseModule)
)]
public class CarRadarDomainTestModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        context.Services.AddSingleton<FakeListingSourceAdapter>();
        context.Services.AddSingleton<IListingSourceAdapter>(sp => sp.GetRequiredService<FakeListingSourceAdapter>());

        Configure<ScrapingOptions>(options => options.Adapters[SourceNames.Biddex] = true);
    }
}
