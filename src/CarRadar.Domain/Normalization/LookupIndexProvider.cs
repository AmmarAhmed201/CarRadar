using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CarRadar.Locations;
using CarRadar.Vehicles;
using Microsoft.Extensions.DependencyInjection;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Uow;

namespace CarRadar.Normalization;

public interface ILookupIndexProvider
{
    Task<LocationIndex> GetLocationIndexAsync();
    Task<VehicleIndex> GetVehicleIndexAsync();

    /// <summary>Drops the cached indexes, e.g. after aliases were edited.</summary>
    void Invalidate();
}

/// <summary>Builds the alias indexes from the lookup tables and keeps them in memory for a while.</summary>
public class LookupIndexProvider : ILookupIndexProvider, ISingletonDependency
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(30);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private (LocationIndex Locations, VehicleIndex Vehicles, DateTime BuiltAt)? _cache;

    public LookupIndexProvider(IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory;
    }

    public async Task<LocationIndex> GetLocationIndexAsync() => (await GetAsync()).Locations;

    public async Task<VehicleIndex> GetVehicleIndexAsync() => (await GetAsync()).Vehicles;

    public void Invalidate() => _cache = null;

    private async Task<(LocationIndex Locations, VehicleIndex Vehicles, DateTime BuiltAt)> GetAsync()
    {
        var cached = _cache;
        if (cached.HasValue && DateTime.UtcNow - cached.Value.BuiltAt < Lifetime)
        {
            return cached.Value;
        }

        await _lock.WaitAsync();
        try
        {
            cached = _cache;
            if (cached.HasValue && DateTime.UtcNow - cached.Value.BuiltAt < Lifetime)
            {
                return cached.Value;
            }

            using var scope = _scopeFactory.CreateScope();
            var uowManager = scope.ServiceProvider.GetRequiredService<IUnitOfWorkManager>();
            using var uow = uowManager.Begin(requiresNew: true, isTransactional: false);

            var built = (
                await BuildLocationsAsync(scope.ServiceProvider),
                await BuildVehiclesAsync(scope.ServiceProvider),
                DateTime.UtcNow);
            await uow.CompleteAsync();

            _cache = built;
            return built;
        }
        finally
        {
            _lock.Release();
        }
    }

    private static async Task<LocationIndex> BuildLocationsAsync(IServiceProvider sp)
    {
        var governorates = (await sp.GetRequiredService<IRepository<Governorate, int>>().GetListAsync()).ToDictionary(g => g.Id);
        var cities = (await sp.GetRequiredService<IRepository<City, int>>().GetListAsync()).ToDictionary(c => c.Id);
        var aliases = await sp.GetRequiredService<IRepository<LocationAlias, int>>().GetListAsync();

        return new LocationIndex(aliases
            .Where(a => governorates.ContainsKey(a.GovernorateId))
            .Select(a =>
            {
                var city = a.CityId.HasValue && cities.TryGetValue(a.CityId.Value, out var c) ? c : null;
                return new LocationIndex.Entry(a.Alias, a.GovernorateId, governorates[a.GovernorateId].NameEn, city?.Id, city?.NameEn);
            }));
    }

    private static async Task<VehicleIndex> BuildVehiclesAsync(IServiceProvider sp)
    {
        var makes = (await sp.GetRequiredService<IRepository<CarMake, int>>().GetListAsync()).ToDictionary(m => m.Id);
        var models = (await sp.GetRequiredService<IRepository<CarModel, int>>().GetListAsync()).ToDictionary(m => m.Id);
        var aliases = await sp.GetRequiredService<IRepository<VehicleAlias, int>>().GetListAsync();

        return new VehicleIndex(aliases
            .Where(a => makes.ContainsKey(a.MakeId))
            .Select(a =>
            {
                var model = a.ModelId.HasValue && models.TryGetValue(a.ModelId.Value, out var m) ? m : null;
                return new VehicleIndex.Entry(a.Alias, a.MakeId, makes[a.MakeId].NameEn, model?.Id, model?.NameEn, a.TitleSafe);
            }));
    }
}
