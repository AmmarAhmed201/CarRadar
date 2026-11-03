using CarRadar.Listings;
using Xunit;

namespace CarRadar.EntityFrameworkCore.Domains;

[Collection(CarRadarTestConsts.CollectionDefinitionName)]
public class EfCoreListingManagerTests : ListingManagerTests<CarRadarEntityFrameworkCoreTestModule>
{
}
