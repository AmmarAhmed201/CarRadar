namespace CarRadar.Listings;

public static class ListingConsts
{
    public const int MaxExternalIdLength = 128;
    public const int MaxSourceUrlLength = 2048;
    public const int MaxTitleLength = 512;
    public const int MaxMakeLength = 64;
    public const int MaxModelLength = 64;
    public const int MaxTrimLength = 128;
    public const int MaxBodyTypeLength = 64;
    public const int MaxColorLength = 64;
    public const int MaxGovernorateLength = 64;
    public const int MaxCityLength = 128;
    public const int MaxImageUrlLength = 2048;
    public const int MaxRawTextLength = 256;
    public const int MaxNoteLength = 4000;
    public const int UrlHashLength = 64;

    /// <summary>Prefix of <c>ExternalId</c> when a source has no id of its own and we key on the normalized URL.</summary>
    public const string UrlHashExternalIdPrefix = "url:";

    /// <summary>A listing that was not seen in this many consecutive successful runs is marked Removed.</summary>
    public const int DefaultMissedRunsBeforeRemoved = 3;

    public const int MinYear = 1950;
}
