using System;
using System.Collections.Generic;
using System.Linq;

namespace CarRadar.Normalization;

/// <summary>
/// Finds whole-word aliases in folded text, longest first. A matched span is blanked out so a shorter alias
/// inside it does not match again ("حدائق اكتوبر" does not also count as "اكتوبر").
/// </summary>
internal sealed class AliasScanner<T>
{
    private readonly List<(string Needle, IReadOnlyList<T> Values)> _aliases;

    public AliasScanner(IEnumerable<(string Alias, T Value)> aliases)
    {
        _aliases = aliases
            .Select(a => (Alias: ArabicText.Fold(a.Alias), a.Value))
            .Where(a => a.Alias.Length > 0)
            .GroupBy(a => a.Alias, StringComparer.Ordinal)
            .Select(g => (" " + g.Key + " ", (IReadOnlyList<T>)g.Select(x => x.Value).Distinct().ToList()))
            .OrderByDescending(a => a.Item1.Length)
            .ToList();
    }

    public int Count => _aliases.Count;

    /// <summary>Each element is the set of values one matched alias stands for.</summary>
    public List<IReadOnlyList<T>> Scan(string? text)
    {
        var hits = new List<IReadOnlyList<T>>();
        var folded = ArabicText.Fold(text);
        if (folded.Length == 0)
        {
            return hits;
        }

        var work = " " + folded + " ";
        foreach (var (needle, values) in _aliases)
        {
            if (needle.Length > work.Length)
            {
                continue;
            }

            int index;
            while ((index = work.IndexOf(needle, StringComparison.Ordinal)) >= 0)
            {
                hits.Add(values);
                // Keep the boundary spaces so neighbouring words still match.
                work = string.Concat(work.AsSpan(0, index + 1), new string('\u0001', needle.Length - 2), work.AsSpan(index + needle.Length - 1));
            }
        }

        return hits;
    }
}
