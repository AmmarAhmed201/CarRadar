using CarRadar.Listings;
using Xunit;

namespace CarRadar.EntityFrameworkCore.Applications;

[Collection(CarRadarTestConsts.CollectionDefinitionName)]
public class EfCoreListingAppServiceTests : ListingAppServiceTests<CarRadarEntityFrameworkCoreTestModule>
{
}
