namespace CarRadar.Sources;

public static class SourceConsts
{
    public const int MaxNameLength = 64;
    public const int MaxBaseUrlLength = 512;
    public const int MaxCronExpressionLength = 64;

    /// <summary>Upper bound for a source's MaxPages; Hatla2ee alone has 700+ result pages.</summary>
    public const int MaxPagesLimit = 1000;
    public const int MaxLastErrorLength = 2000;

    /// <summary>Default schedule: every day at 06:00 (evaluated in the Africa/Cairo time zone).</summary>
    public const string DefaultCronExpression = "0 6 * * *";

    public const string CairoTimeZoneId = "Africa/Cairo";
}
