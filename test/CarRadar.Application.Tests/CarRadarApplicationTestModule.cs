using Volo.Abp.Modularity;

namespace CarRadar;

[DependsOn(
    typeof(CarRadarApplicationModule),
    typeof(CarRadarDomainTestModule)
)]
public class CarRadarApplicationTestModule : AbpModule
{

}
