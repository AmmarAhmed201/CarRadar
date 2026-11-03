using CarRadar.Data;
using Xunit;

namespace CarRadar.EntityFrameworkCore.Domains;

[Collection(CarRadarTestConsts.CollectionDefinitionName)]
public class EfCoreLookupSeedTests : LookupSeedTests<CarRadarEntityFrameworkCoreTestModule>
{
}
