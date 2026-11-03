using Xunit;

namespace CarRadar.EntityFrameworkCore;

[CollectionDefinition(CarRadarTestConsts.CollectionDefinitionName)]
public class CarRadarEntityFrameworkCoreCollection : ICollectionFixture<CarRadarEntityFrameworkCoreFixture>
{

}
