using System;
using System.Threading.Tasks;
using CarRadar.Locations;
using CarRadar.Normalization;
using CarRadar.Sources;
using Shouldly;
using Volo.Abp.Data;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Modularity;
using Xunit;

namespace CarRadar.Data;

public abstract class LookupSeedTests<TStartupModule> : CarRadarDomainTestBase<TStartupModule>
    where TStartupModule : IAbpModule
{
    [Fact]
    public async Task Seeds_all_27_governorates_and_the_known_sources()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            (await GetRequiredService<IRepository<Governorate, int>>().GetCountAsync()).ShouldBe(27);
            var sources = GetRequiredService<IRepository<Source, Guid>>();
            (await sources.GetAsync(s => s.Name == SourceNames.Biddex)).CronExpression.ShouldBe(SourceConsts.DefaultCronExpression);
            (await sources.GetAsync(s => s.Name == SourceNames.Manual)).IsEnabled.ShouldBeFalse();
        });
    }

    [Fact]
    public async Task Seeding_twice_adds_nothing()
    {
        long aliasesBefore = 0;
        await WithUnitOfWorkAsync(async () =>
            aliasesBefore = await GetRequiredService<IRepository<LocationAlias, int>>().GetCountAsync());

        await GetRequiredService<IDataSeeder>().SeedAsync();

        await WithUnitOfWorkAsync(async () =>
            (await GetRequiredService<IRepository<LocationAlias, int>>().GetCountAsync()).ShouldBe(aliasesBefore));
    }

    [Fact]
    public async Task Index_built_from_the_database_resolves_aliases()
    {
        var provider = GetRequiredService<ILookupIndexProvider>();

        var location = (await provider.GetLocationIndexAsync()).Match("التجمع الخامس");
        location.ShouldNotBeNull();
        location.City.ShouldBe("New Cairo");

        var vehicle = (await provider.GetVehicleIndexAsync()).Match(null, null, "هيونداي النترا");
        vehicle.ShouldNotBeNull();
        vehicle.Model.ShouldBe("Elantra");
    }
}
