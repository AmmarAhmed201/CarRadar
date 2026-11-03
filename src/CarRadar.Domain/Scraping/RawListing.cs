namespace CarRadar.Scraping;

/// <summary>
/// An ad exactly as an adapter read it, before normalization. Adapters copy what the page says and
/// never guess: leave a property null when the page does not show it.
/// </summary>
public record RawListing
{
    /// <summary>The site's own id for the ad, when it has one.</summary>
    public string? ExternalId { get; init; }

    /// <summary>Absolute URL of the original ad. Required.</summary>
    public required string SourceUrl { get; init; }

    public string? Title { get; init; }
    public string? Make { get; init; }
    public string? Model { get; init; }
    public string? Trim { get; init; }

    /// <summary>Price as displayed ("٤٥٠ ألف", "450,000 EGP").</summary>
    public string? PriceText { get; init; }

    /// <summary>Price from structured data (JSON-LD offers.price). Used only when <see cref="PriceCurrency"/> is EGP or empty.</summary>
    public decimal? PriceValue { get; init; }
    public string? PriceCurrency { get; init; }

    public string? YearText { get; init; }
    public string? KilometersText { get; init; }
    public string? TransmissionText { get; init; }
    public string? FuelTypeText { get; init; }
    public string? BodyType { get; init; }
    public string? Color { get; init; }

    /// <summary>Free-text location ("التجمع الخامس، القاهرة").</summary>
    public string? LocationText { get; init; }
    public string? GovernorateText { get; init; }
    public string? CityText { get; init; }

    public string? SellerTypeText { get; init; }
    public string? NegotiableText { get; init; }
    public string? ImageUrl { get; init; }

    /// <summary>The JSON (or a JSON wrapper of the HTML fields) the adapter read this ad from.</summary>
    public string? RawJson { get; init; }
}
