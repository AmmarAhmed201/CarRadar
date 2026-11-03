using System.Collections.Generic;
using System.Linq;

namespace CarRadar.Normalization;

public sealed record VehicleMatch(int? MakeId, string? Make, int? ModelId, string? Model);

/// <summary>Resolves make and model spellings ("هيونداي النترا", "Hyundai Elantra HD") to canonical names.</summary>
public sealed class VehicleIndex
{
    /// <summary>One alias row. <see cref="ModelId"/> null means the alias names a make.</summary>
    public sealed record Entry(string Alias, int MakeId, string Make, int? ModelId, string? Model, bool TitleSafe = true);

    private readonly AliasScanner<Entry> _makes;
    private readonly AliasScanner<Entry> _titleMakes;
    private readonly AliasScanner<Entry> _models;
    private readonly AliasScanner<Entry> _titleModels;

    public VehicleIndex(IEnumerable<Entry> entries)
    {
        var list = entries.Select(e => e with { Alias = ArabicText.Fold(e.Alias) }).ToList();
        var makes = list.Where(e => e.ModelId == null).ToList();
        var models = list.Where(e => e.ModelId != null).ToList();

        _makes = Scanner(makes);
        _titleMakes = Scanner(makes.Where(e => e.TitleSafe));
        _models = Scanner(models);
        _titleModels = Scanner(models.Where(e => e.TitleSafe));
    }

    /// <summary>
    /// Uses the make/model fields first and the title as a fallback. A model that exists under one make only
    /// ("النترا") also gives the make. Numeric model names ("128", "301") are trusted only with a known make.
    /// </summary>
    public VehicleMatch? Match(string? makeText, string? modelText, string? title)
    {
        var make = FindMake(_makes, makeText) ?? FindMake(_titleMakes, title);
        var model = FindModel(_models, modelText, make?.MakeId) ?? FindModel(_titleModels, title, make?.MakeId);

        if (make == null && model == null)
        {
            return null;
        }

        return model != null
            ? new VehicleMatch(model.MakeId, model.Make, model.ModelId, model.Model)
            : new VehicleMatch(make!.MakeId, make.Make, null, null);
    }

    private static Entry? FindMake(AliasScanner<Entry> scanner, string? text)
    {
        var makes = scanner.Scan(text).SelectMany(h => h).DistinctBy(e => e.MakeId).ToList();
        return makes.Count == 1 ? makes[0] : null;
    }

    private static Entry? FindModel(AliasScanner<Entry> scanner, string? text, int? makeId)
    {
        var models = scanner.Scan(text)
            .SelectMany(h => h)
            .Where(e => makeId == null ? !e.Alias.All(char.IsDigit) : e.MakeId == makeId)
            .DistinctBy(e => e.ModelId)
            .ToList();

        return models.Count == 1 ? models[0] : null;
    }

    private static AliasScanner<Entry> Scanner(IEnumerable<Entry> entries) =>
        new(entries.Select(e => (e.Alias, e)));
}
