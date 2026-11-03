using CarRadar.Scraping;
using Xunit;

namespace CarRadar.EntityFrameworkCore.Domains;

[Collection(CarRadarTestConsts.CollectionDefinitionName)]
public class EfCoreScrapeRunnerTests : ScrapeRunnerTests<CarRadarEntityFrameworkCoreTestModule>
{
}
