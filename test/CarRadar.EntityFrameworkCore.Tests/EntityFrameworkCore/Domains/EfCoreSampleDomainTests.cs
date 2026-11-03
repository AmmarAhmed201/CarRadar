using CarRadar.Samples;
using Xunit;

namespace CarRadar.EntityFrameworkCore.Domains;

[Collection(CarRadarTestConsts.CollectionDefinitionName)]
public class EfCoreSampleDomainTests : SampleDomainTests<CarRadarEntityFrameworkCoreTestModule>
{

}
