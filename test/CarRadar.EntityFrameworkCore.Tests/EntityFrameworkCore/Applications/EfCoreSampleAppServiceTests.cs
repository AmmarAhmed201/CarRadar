using CarRadar.Samples;
using Xunit;

namespace CarRadar.EntityFrameworkCore.Applications;

[Collection(CarRadarTestConsts.CollectionDefinitionName)]
public class EfCoreSampleAppServiceTests : SampleAppServiceTests<CarRadarEntityFrameworkCoreTestModule>
{

}
