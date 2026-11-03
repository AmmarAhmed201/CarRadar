using CarRadar.EntityFrameworkCore;
using Volo.Abp.Autofac;
using Volo.Abp.Modularity;

namespace CarRadar.DbMigrator;

[DependsOn(
    typeof(AbpAutofacModule),
    typeof(CarRadarEntityFrameworkCoreModule),
    typeof(CarRadarApplicationContractsModule)
)]
public class CarRadarDbMigratorModule : AbpModule
{
}
