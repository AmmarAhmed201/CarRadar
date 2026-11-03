using System.Collections.Generic;
using CarRadar.Data;
using CarRadar.Normalization;

namespace CarRadar.Normalization;

/// <summary>Builds the alias indexes from the real seed files, with ids assigned in file order.</summary>
public static class TestLookups
{
    private static LocationIndex? _locations;
    private static VehicleIndex? _vehicles;

    public static LocationIndex Locations => _locations ??= BuildLocations();
    public static VehicleIndex Vehicles => _vehicles ??= BuildVehicles();

    private static LocationIndex BuildLocations()
    {
        var entries = new List<LocationIndex.Entry>();
        int governorateId = 0, cityId = 0;
        foreach (var g in CarRadarSeedData.Locations().Governorates)
        {
            governorateId++;
            foreach (var alias in Names(g.En, g.Ar, g.Aliases))
            {
                entries.Add(new LocationIndex.Entry(alias, governorateId, g.En, null, null));
            }

            foreach (var c in g.Cities)
            {
                cityId++;
                foreach (var alias in Names(c.En, c.Ar, c.Aliases))
                {
                    entries.Add(new LocationIndex.Entry(alias, governorateId, g.En, cityId, c.En));
                }
            }
        }

        return new LocationIndex(entries);
    }

    private static VehicleIndex BuildVehicles()
    {
        var entries = new List<VehicleIndex.Entry>();
        int makeId = 0, modelId = 0;
        foreach (var m in CarRadarSeedData.Vehicles().Makes)
        {
            makeId++;
            foreach (var alias in Names(m.En, m.Ar, m.Aliases))
            {
                entries.Add(new VehicleIndex.Entry(alias, makeId, m.En, null, null, m.TitleSafe));
            }

            foreach (var md in m.Models)
            {
                modelId++;
                foreach (var alias in Names(md.En, md.Ar, md.Aliases))
                {
                    entries.Add(new VehicleIndex.Entry(alias, makeId, m.En, modelId, md.En, md.TitleSafe));
                }
            }
        }

        return new VehicleIndex(entries);
    }

    private static IEnumerable<string> Names(string en, string ar, IEnumerable<string> aliases)
    {
        yield return en;
        yield return ar;
        foreach (var a in aliases)
        {
            yield return a;
        }
    }
}
