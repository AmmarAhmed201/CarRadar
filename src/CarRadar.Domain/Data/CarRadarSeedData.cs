using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace CarRadar.Data;

/// <summary>Reads the embedded seed files (Data/Seed/*.json).</summary>
internal static class CarRadarSeedData
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public static LocationSeed Locations() => Load<LocationSeed>("egypt-locations.json");

    public static VehicleSeed Vehicles() => Load<VehicleSeed>("car-makes.json");

    private static T Load<T>(string fileName)
    {
        var assembly = typeof(CarRadarSeedData).Assembly;
        var resource = assembly.GetManifestResourceNames().Single(n => n.EndsWith("." + fileName, StringComparison.Ordinal));
        using var stream = assembly.GetManifestResourceStream(resource)!;
        return JsonSerializer.Deserialize<T>(stream, JsonOptions)
               ?? throw new InvalidDataException($"Seed file {fileName} is empty.");
    }

    internal sealed record LocationSeed(List<GovernorateSeed> Governorates);
    internal sealed record GovernorateSeed(string Code, string En, string Ar, List<string> Aliases, List<NamedSeed> Cities);
    internal sealed record NamedSeed(string En, string Ar, List<string> Aliases);
    internal sealed record VehicleSeed(List<MakeSeed> Makes);
    internal sealed record MakeSeed(string En, string Ar, List<string> Aliases, List<ModelSeed> Models, bool TitleSafe = true);
    internal sealed record ModelSeed(string En, string Ar, List<string> Aliases, bool TitleSafe = true);
}
