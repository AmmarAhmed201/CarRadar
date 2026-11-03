using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CarRadar.Locations;
using CarRadar.Normalization;
using CarRadar.Sources;
using CarRadar.Vehicles;
using Volo.Abp.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Uow;

namespace CarRadar.Data;

/// <summary>
/// Seeds governorates, cities, location aliases, makes, models, vehicle aliases and the known sources.
/// Idempotent: it only adds rows that are missing, so new aliases in the JSON files are picked up by
/// running the DbMigrator again.
/// </summary>
public class CarRadarLookupDataSeedContributor : IDataSeedContributor, ITransientDependency
{
    private readonly IRepository<Governorate, int> _governorates;
    private readonly IRepository<City, int> _cities;
    private readonly IRepository<LocationAlias, int> _locationAliases;
    private readonly IRepository<CarMake, int> _makes;
    private readonly IRepository<CarModel, int> _models;
    private readonly IRepository<VehicleAlias, int> _vehicleAliases;
    private readonly IRepository<Source, Guid> _sources;
    private readonly SourceManager _sourceManager;
    private readonly ILookupIndexProvider _lookupIndexProvider;

    public CarRadarLookupDataSeedContributor(
        IRepository<Governorate, int> governorates,
        IRepository<City, int> cities,
        IRepository<LocationAlias, int> locationAliases,
        IRepository<CarMake, int> makes,
        IRepository<CarModel, int> models,
        IRepository<VehicleAlias, int> vehicleAliases,
        IRepository<Source, Guid> sources,
        SourceManager sourceManager,
        ILookupIndexProvider lookupIndexProvider)
    {
        _governorates = governorates;
        _cities = cities;
        _locationAliases = locationAliases;
        _makes = makes;
        _models = models;
        _vehicleAliases = vehicleAliases;
        _sources = sources;
        _sourceManager = sourceManager;
        _lookupIndexProvider = lookupIndexProvider;
    }

    [UnitOfWork]
    public virtual async Task SeedAsync(DataSeedContext context)
    {
        await SeedLocationsAsync();
        await SeedVehiclesAsync();
        await SeedSourcesAsync();
        _lookupIndexProvider.Invalidate();
    }

    private async Task SeedLocationsAsync()
    {
        var seed = CarRadarSeedData.Locations();
        var governorates = (await _governorates.GetListAsync()).ToDictionary(g => g.Code);
        var cities = (await _cities.GetListAsync()).ToDictionary(c => (c.GovernorateId, c.NameEn));
        var aliases = (await _locationAliases.GetListAsync()).Select(a => (a.Alias, a.GovernorateId, a.CityId)).ToHashSet();
        var newAliases = new List<LocationAlias>();

        void AddAliases(IEnumerable<string> names, int governorateId, int? cityId)
        {
            foreach (var folded in names.Select(ArabicText.Fold).Where(a => a.Length > 0).Distinct())
            {
                if (aliases.Add((folded, governorateId, cityId)))
                {
                    newAliases.Add(new LocationAlias(folded, governorateId, cityId));
                }
            }
        }

        var order = 0;
        foreach (var g in seed.Governorates)
        {
            order++;
            if (!governorates.TryGetValue(g.Code, out var governorate))
            {
                governorate = await _governorates.InsertAsync(new Governorate(g.Code, g.En, g.Ar, order), autoSave: true);
                governorates[g.Code] = governorate;
            }

            AddAliases(g.Aliases.Prepend(g.Ar).Prepend(g.En), governorate.Id, null);

            foreach (var c in g.Cities)
            {
                if (!cities.TryGetValue((governorate.Id, c.En), out var city))
                {
                    city = await _cities.InsertAsync(new City(governorate.Id, c.En, c.Ar), autoSave: true);
                    cities[(governorate.Id, c.En)] = city;
                }

                AddAliases(c.Aliases.Prepend(c.Ar).Prepend(c.En), governorate.Id, city.Id);
            }
        }

        await _locationAliases.InsertManyAsync(newAliases, autoSave: true);
    }

    private async Task SeedVehiclesAsync()
    {
        var seed = CarRadarSeedData.Vehicles();
        var makes = (await _makes.GetListAsync()).ToDictionary(m => m.NameEn);
        var models = (await _models.GetListAsync()).ToDictionary(m => (m.MakeId, m.NameEn));
        var aliases = (await _vehicleAliases.GetListAsync()).Select(a => (a.Alias, a.MakeId, a.ModelId)).ToHashSet();
        var newAliases = new List<VehicleAlias>();

        void AddAliases(IEnumerable<string> names, int makeId, int? modelId, bool titleSafe)
        {
            foreach (var folded in names.Select(ArabicText.Fold).Where(a => a.Length > 0).Distinct())
            {
                if (aliases.Add((folded, makeId, modelId)))
                {
                    newAliases.Add(new VehicleAlias(folded, makeId, modelId, titleSafe));
                }
            }
        }

        foreach (var m in seed.Makes)
        {
            if (!makes.TryGetValue(m.En, out var make))
            {
                make = await _makes.InsertAsync(new CarMake(m.En, m.Ar), autoSave: true);
                makes[m.En] = make;
            }

            AddAliases(m.Aliases.Prepend(m.Ar).Prepend(m.En), make.Id, null, m.TitleSafe);

            foreach (var md in m.Models)
            {
                if (!models.TryGetValue((make.Id, md.En), out var model))
                {
                    model = await _models.InsertAsync(new CarModel(make.Id, md.En, md.Ar), autoSave: true);
                    models[(make.Id, md.En)] = model;
                }

                AddAliases(md.Aliases.Prepend(md.Ar).Prepend(md.En), make.Id, model.Id, md.TitleSafe);
            }
        }

        await _vehicleAliases.InsertManyAsync(newAliases, autoSave: true);
    }

    private async Task SeedSourcesAsync()
    {
        // MaxPages leaves room above each site's size today so a run can reach the last page (only complete runs
        // retire ads): Biddex ~51 pages of 12, CarSemsar ~18 of 20, Hatla2ee ~730 of 26, ContactCars of 25.
        // The strategy is how the adapter reads the site: Dubizzle, Hatla2ee and ContactCars refuse .NET's HTTP client.
        var known = new[]
        {
            (SourceNames.Manual, "manual", SourceStrategy.Html, false, 1),
            (SourceNames.Biddex, "https://www.biddex.com/ar/cars/used", SourceStrategy.JsonLd, true, 80),
            (SourceNames.CarSemsar, "https://www.carsemsar.com/en/egypt", SourceStrategy.Html, true, 30),
            (SourceNames.Dubizzle, "https://www.dubizzle.com.eg/en/vehicles/cars-for-sale/", SourceStrategy.Headless, true, 20),
            (SourceNames.Hatla2ee, "https://eg.hatla2ee.com/en/car", SourceStrategy.Headless, true, 800),
            (SourceNames.ContactCars, "https://www.contactcars.com/en/used-cars", SourceStrategy.Headless, true, 200)
        };

        foreach (var (name, baseUrl, strategy, enabled, maxPages) in known)
        {
            var source = await _sources.FirstOrDefaultAsync(s => s.Name == name);
            if (source == null)
            {
                await _sources.InsertAsync(await _sourceManager.CreateAsync(name, baseUrl, strategy, isEnabled: enabled, maxPages: maxPages), autoSave: true);
            }
            else if (source.Strategy != strategy)
            {
                // How a site is read follows the code; schedules, pages and on/off stay as the admin set them.
                source.SetStrategy(strategy);
                await _sources.UpdateAsync(source, autoSave: true);
            }
        }
    }
}
