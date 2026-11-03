using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace CarRadar.Listings;

/// <summary>
/// A used-car ad on a source site. Identity is (SourceId, ExternalId); <see cref="SourceUrl"/> always points
/// at the original ad. Fields are only ever set from what the source showed: a field that could not be
/// parsed stays null and its raw text is kept next to it.
/// </summary>
public class Listing : AuditedAggregateRoot<Guid>
{
    public Guid SourceId { get; private set; }
    public string ExternalId { get; private set; } = default!;
    public string SourceUrl { get; private set; } = default!;

    /// <summary>SHA-256 of the normalized URL; used to find the same ad pasted twice.</summary>
    public string UrlHash { get; private set; } = default!;

    public string? Title { get; private set; }
    public string? Make { get; private set; }
    public string? Model { get; private set; }
    public string? Trim { get; private set; }
    public int? Year { get; private set; }
    public int? Kilometers { get; private set; }
    public TransmissionType? Transmission { get; private set; }
    public FuelType? FuelType { get; private set; }
    public string? BodyType { get; private set; }
    public string? Color { get; private set; }

    /// <summary>Asking price in EGP.</summary>
    public decimal? Price { get; private set; }
    public bool IsNegotiable { get; private set; }

    /// <summary>The price before the latest change, so "price dropped" needs no history join.</summary>
    public decimal? PreviousPrice { get; private set; }
    public DateTime? PriceChangedAt { get; private set; }

    public int? GovernorateId { get; private set; }
    public string? Governorate { get; private set; }
    public int? CityId { get; private set; }
    public string? City { get; private set; }
    public SellerType? SellerType { get; private set; }
    public string? ImageUrl { get; private set; }

    public DateTime FirstSeenAt { get; private set; }
    public DateTime LastSeenAt { get; private set; }
    public ListingStatus Status { get; private set; }
    public DateTime? RemovedAt { get; private set; }

    /// <summary>Successful runs in a row that did not see this ad.</summary>
    public int MissedRunCount { get; private set; }

    public string? PriceText { get; private set; }
    public string? KilometersText { get; private set; }
    public string? YearText { get; private set; }
    public string? LocationText { get; private set; }
    public string? RawJson { get; private set; }

    protected Listing()
    {
    }

    internal Listing(Guid id, Guid sourceId, ListingSnapshot snapshot, DateTime seenAt)
        : base(id)
    {
        SourceId = sourceId;
        ExternalId = Check.NotNullOrWhiteSpace(snapshot.EffectiveExternalId, nameof(snapshot.ExternalId), ListingConsts.MaxExternalIdLength);
        FirstSeenAt = seenAt;
        LastSeenAt = seenAt;
        Status = ListingStatus.Active;
        Price = snapshot.Price;
        PriceChangedAt = snapshot.Price.HasValue ? seenAt : null;
        CopyDescriptiveFields(snapshot, overwriteWithNull: true);
    }

    /// <summary>Applies a fresh observation from the source. Returns whether anything visible changed.</summary>
    internal ListingChange Observe(ListingSnapshot snapshot, DateTime seenAt)
    {
        var before = Fingerprint();

        LastSeenAt = seenAt;
        MissedRunCount = 0;
        if (Status == ListingStatus.Removed)
        {
            // It came back: the source still shows it.
            Status = ListingStatus.Active;
            RemovedAt = null;
        }

        // A missing value in one run (layout change, parse failure) must not erase what we saw before.
        CopyDescriptiveFields(snapshot, overwriteWithNull: false);

        decimal? oldPrice = null;
        var priceChanged = false;
        if (snapshot.Price.HasValue && snapshot.Price != Price)
        {
            oldPrice = Price;
            PreviousPrice = Price;
            Price = snapshot.Price;
            PriceChangedAt = seenAt;
            priceChanged = true;
        }

        return new ListingChange(before != Fingerprint() || priceChanged, priceChanged, oldPrice);
    }

    /// <summary>Called when a complete run did not see this ad.</summary>
    internal bool MarkMissed(int missedRunsBeforeRemoved, DateTime now)
    {
        if (Status != ListingStatus.Active)
        {
            return false;
        }

        MissedRunCount++;
        if (MissedRunCount < missedRunsBeforeRemoved)
        {
            return false;
        }

        Status = ListingStatus.Removed;
        RemovedAt = now;
        return true;
    }

    public void MarkSold(DateTime now)
    {
        Status = ListingStatus.Sold;
        RemovedAt = now;
    }

    private void CopyDescriptiveFields(ListingSnapshot s, bool overwriteWithNull)
    {
        // The URL and its hash always follow the latest observation.
        SourceUrl = Check.NotNullOrWhiteSpace(s.SourceUrl, nameof(s.SourceUrl), ListingConsts.MaxSourceUrlLength);
        UrlHash = Check.NotNullOrWhiteSpace(s.UrlHash, nameof(s.UrlHash), ListingConsts.UrlHashLength);

        Title = Pick(Title, Cut(s.Title, ListingConsts.MaxTitleLength), overwriteWithNull);
        Make = Pick(Make, Cut(s.Make, ListingConsts.MaxMakeLength), overwriteWithNull);
        Model = Pick(Model, Cut(s.Model, ListingConsts.MaxModelLength), overwriteWithNull);
        Trim = Pick(Trim, Cut(s.Trim, ListingConsts.MaxTrimLength), overwriteWithNull);
        Year = Pick(Year, s.Year, overwriteWithNull);
        Kilometers = Pick(Kilometers, s.Kilometers, overwriteWithNull);
        Transmission = Pick(Transmission, s.Transmission, overwriteWithNull);
        FuelType = Pick(FuelType, s.FuelType, overwriteWithNull);
        BodyType = Pick(BodyType, Cut(s.BodyType, ListingConsts.MaxBodyTypeLength), overwriteWithNull);
        Color = Pick(Color, Cut(s.Color, ListingConsts.MaxColorLength), overwriteWithNull);
        IsNegotiable = s.IsNegotiable;
        SellerType = Pick(SellerType, s.SellerType, overwriteWithNull);
        ImageUrl = Pick(ImageUrl, Cut(s.ImageUrl, ListingConsts.MaxImageUrlLength), overwriteWithNull);

        // Governorate and city move together so a new governorate never keeps an old city.
        if (overwriteWithNull || s.GovernorateId.HasValue)
        {
            GovernorateId = s.GovernorateId;
            Governorate = Cut(s.Governorate, ListingConsts.MaxGovernorateLength);
            CityId = s.CityId;
            City = Cut(s.City, ListingConsts.MaxCityLength);
        }

        // Raw values always reflect the latest observation.
        PriceText = Cut(s.PriceText, ListingConsts.MaxRawTextLength);
        KilometersText = Cut(s.KilometersText, ListingConsts.MaxRawTextLength);
        YearText = Cut(s.YearText, ListingConsts.MaxRawTextLength);
        LocationText = Cut(s.LocationText, ListingConsts.MaxRawTextLength);
        RawJson = s.RawJson ?? RawJson;
    }

    private string Fingerprint() => string.Join('|',
        SourceUrl, Title, Make, Model, Trim, Year, Kilometers, Transmission, FuelType, BodyType, Color,
        IsNegotiable, GovernorateId, CityId, SellerType, ImageUrl, Status);

    private static T? Pick<T>(T? current, T? incoming, bool overwriteWithNull) where T : struct =>
        incoming.HasValue || overwriteWithNull ? incoming : current;

    private static string? Pick(string? current, string? incoming, bool overwriteWithNull) =>
        incoming != null || overwriteWithNull ? incoming : current;

    private static string? Cut(string? value, int max)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        value = value.Trim();
        return value.Length > max ? value[..max] : value;
    }
}

public readonly record struct ListingChange(bool IsUpdated, bool IsPriceChanged, decimal? OldPrice);
