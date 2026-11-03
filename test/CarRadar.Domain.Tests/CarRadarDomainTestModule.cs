using Volo.Abp.Modularity;

namespace CarRadar;

[DependsOn(
    typeof(CarRadarDomainModule),
    typeof(CarRadarTestBaseModule)
)]
public class CarRadarDomainTestModule : AbpModule
{

}
