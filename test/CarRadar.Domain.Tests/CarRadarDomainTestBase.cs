using Volo.Abp.Modularity;

namespace CarRadar;

/* Inherit from this class for your domain layer tests. */
public abstract class CarRadarDomainTestBase<TStartupModule> : CarRadarTestBase<TStartupModule>
    where TStartupModule : IAbpModule
{

}
