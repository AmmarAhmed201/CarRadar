using CarRadar.Dashboard;
using Xunit;

namespace CarRadar.EntityFrameworkCore.Applications;

[Collection(CarRadarTestConsts.CollectionDefinitionName)]
public class EfCoreDashboardAndDigestTests : DashboardAndDigestTests<CarRadarEntityFrameworkCoreTestModule>
{
}
