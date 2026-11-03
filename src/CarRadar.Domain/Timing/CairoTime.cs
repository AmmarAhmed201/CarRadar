using System;
using CarRadar.Sources;

namespace CarRadar.Timing;

/// <summary>Africa/Cairo: schedules run on it and the dashboard counts days in it.</summary>
public static class CairoTime
{
    /// <summary>Africa/Cairo, with the Windows id as a fallback for hosts without ICU time-zone data.</summary>
    public static TimeZoneInfo Zone { get; } = Find();

    /// <summary>The Cairo wall-clock time of a stored time (UTC if marked so, otherwise the server's local time).</summary>
    public static DateTime ToCairo(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => TimeZoneInfo.ConvertTimeFromUtc(value, Zone),
        _ => TimeZoneInfo.ConvertTime(DateTime.SpecifyKind(value, DateTimeKind.Local), Zone)
    };

    private static TimeZoneInfo Find()
    {
        foreach (var id in new[] { SourceConsts.CairoTimeZoneId, "Egypt Standard Time" })
        {
            if (TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone))
            {
                return zone;
            }
        }

        throw new TimeZoneNotFoundException($"Neither {SourceConsts.CairoTimeZoneId} nor 'Egypt Standard Time' is installed on this machine.");
    }
}
