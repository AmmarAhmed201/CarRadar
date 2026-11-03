using Volo.Abp.Modularity;

namespace CarRadar;

public abstract class CarRadarApplicationTestBase<TStartupModule> : CarRadarTestBase<TStartupModule>
    where TStartupModule : IAbpModule
{

}
