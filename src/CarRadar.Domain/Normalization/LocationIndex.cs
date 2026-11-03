using System.Collections.Generic;
using System.Linq;

namespace CarRadar.Normalization;

public sealed record LocationMatch(int GovernorateId, string Governorate, int? CityId, string? City);

/// <summary>Resolves free location text to a governorate and, when it is clear, a city.</summary>
public sealed class LocationIndex
{
    /// <summary>One alias row. <see cref="CityId"/> null means the alias names a governorate.</summary>
    public sealed record Entry(string Alias, int GovernorateId, string Governorate, int? CityId, string? City);

    private readonly AliasScanner<Entry> _scanner;

    public LocationIndex(IEnumerable<Entry> entries)
    {
        var list = entries.ToList();

        // When the same spelling is both a governorate and a city ("دمياط"), read it as the governorate:
        // the text does not say which city of the governorate is meant.
        var governorateAliases = list
            .Where(e => e.CityId == null)
            .Select(e => ArabicText.Fold(e.Alias))
            .ToHashSet();

        _scanner = new AliasScanner<Entry>(list
            .Where(e => e.CityId == null || !governorateAliases.Contains(ArabicText.Fold(e.Alias)))
            .Select(e => (e.Alias, e with { Alias = string.Empty })));
    }

    public int AliasCount => _scanner.Count;

    /// <summary>
    /// Matches all given texts together (for example the governorate field, the city field and a free location line).
    /// Returns null when nothing matches or the text points at different places.
    /// </summary>
    public LocationMatch? Match(params string?[] texts)
    {
        var hits = texts.SelectMany(_scanner.Scan).ToList();
        if (hits.Count == 0)
        {
            return null;
        }

        var governorateHints = hits
            .Where(h => h.All(e => e.CityId == null))
            .SelectMany(h => h)
            .Select(e => e.GovernorateId)
            .Distinct()
            .ToList();

        if (governorateHints.Count > 1)
        {
            return null;
        }

        var cityHits = hits
            .Where(h => h.Any(e => e.CityId != null))
            .Select(h => h.Where(e => e.CityId != null && (governorateHints.Count == 0 || e.GovernorateId == governorateHints[0])).ToList())
            .Where(h => h.Count > 0)
            .ToList();

        var definiteCities = cityHits
            .Where(h => h.Count == 1)
            .Select(h => h[0])
            .DistinctBy(e => e.CityId)
            .ToList();

        if (definiteCities.Count == 1)
        {
            var c = definiteCities[0];
            return new LocationMatch(c.GovernorateId, c.Governorate, c.CityId, c.City);
        }

        // Several cities, or an alias shared by cities: settle for the governorate if they all agree on it.
        var governorates = cityHits.SelectMany(h => h)
            .Select(e => (e.GovernorateId, e.Governorate))
            .Concat(hits.Where(h => h.All(e => e.CityId == null)).SelectMany(h => h).Select(e => (e.GovernorateId, e.Governorate)))
            .Distinct()
            .ToList();

        return governorates.Count == 1
            ? new LocationMatch(governorates[0].GovernorateId, governorates[0].Governorate, null, null)
            : null;
    }
}
