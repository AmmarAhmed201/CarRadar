using CarRadar.Sources;
using Xunit;

namespace CarRadar.EntityFrameworkCore.Applications;

[Collection(CarRadarTestConsts.CollectionDefinitionName)]
public class EfCoreSourceAppServiceTests : SourceAppServiceTests<CarRadarEntityFrameworkCoreTestModule>
{
}
