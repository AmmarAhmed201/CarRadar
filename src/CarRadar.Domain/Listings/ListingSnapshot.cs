namespace CarRadar.Listings;

/// <summary>
/// One observation of an ad after normalization. A null value means "not given or could not be parsed";
/// the matching *Text property keeps what the source actually said.
/// </summary>
public record ListingSnapshot
{
    /// <summary>The site's own id. Null when the site has none; the normalized URL hash is used instead.</summary>
    public string? ExternalId { get; init; }
    public required string SourceUrl { get; init; }
    public required string UrlHash { get; init; }

    public string? Title { get; init; }
    public string? Make { get; init; }
    public string? Model { get; init; }
    public string? Trim { get; init; }
    public int? Year { get; init; }
    public int? Kilometers { get; init; }
    public TransmissionType? Transmission { get; init; }
    public FuelType? FuelType { get; init; }
    public string? BodyType { get; init; }
    public string? Color { get; init; }
    public decimal? Price { get; init; }
    public bool IsNegotiable { get; init; }
    public int? GovernorateId { get; init; }
    public string? Governorate { get; init; }
    public int? CityId { get; init; }
    public string? City { get; init; }
    public SellerType? SellerType { get; init; }
    public string? ImageUrl { get; init; }

    public string? PriceText { get; init; }
    public string? KilometersText { get; init; }
    public string? YearText { get; init; }
    public string? LocationText { get; init; }
    public string? RawJson { get; init; }

    public string EffectiveExternalId => string.IsNullOrWhiteSpace(ExternalId)
        ? ListingConsts.UrlHashExternalIdPrefix + UrlHash
        : ExternalId.Trim();
}
