using System;
using System.Threading.Tasks;
using CarRadar.Listings;
using CarRadar.Scraping;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Timing;

namespace CarRadar.Normalization;

public interface IListingNormalizer
{
    /// <summary>Returns null when the ad has no usable absolute URL; such ads are skipped.</summary>
    Task<ListingSnapshot?> NormalizeAsync(RawListing raw);
}

public class ListingNormalizer : IListingNormalizer, ITransientDependency
{
    private readonly ILookupIndexProvider _lookups;
    private readonly IClock _clock;

    public ListingNormalizer(ILookupIndexProvider lookups, IClock clock)
    {
        _lookups = lookups;
        _clock = clock;
    }

    public async Task<ListingSnapshot?> NormalizeAsync(RawListing raw)
    {
        var locations = await _lookups.GetLocationIndexAsync();
        var vehicles = await _lookups.GetVehicleIndexAsync();
        return Normalize(raw, locations, vehicles, _clock.Now.Year);
    }

    /// <summary>Pure mapping, kept static so tests can run it without a database.</summary>
    public static ListingSnapshot? Normalize(RawListing raw, LocationIndex locations, VehicleIndex vehicles, int currentYear)
    {
        var canonicalUrl = UrlNormalizer.Normalize(raw.SourceUrl);
        if (canonicalUrl == null)
        {
            return null;
        }

        var parsedPrice = ListingValueParser.ParsePrice(raw.PriceText);
        var price = raw.PriceValue.HasValue
            ? ListingValueParser.ValidatePrice(raw.PriceValue, raw.PriceCurrency)
            : parsedPrice.Value;

        var vehicle = vehicles.Match(raw.Make, raw.Model, raw.Title);
        var location = locations.Match(raw.GovernorateText, raw.CityText, raw.LocationText);

        // Year: the dedicated field, else a single year written in the title ("Elantra 2016").
        var year = ListingValueParser.ParseYear(raw.YearText, currentYear)
                   ?? (raw.YearText == null ? ListingValueParser.ParseYear(raw.Title, currentYear) : null);

        return new ListingSnapshot
        {
            ExternalId = Clean(raw.ExternalId),
            SourceUrl = raw.SourceUrl.Trim(),
            UrlHash = UrlNormalizer.Hash(canonicalUrl),
            Title = Clean(raw.Title),
            // Canonical names when the alias table knows them; otherwise exactly what the source said.
            Make = vehicle?.Make ?? Clean(raw.Make),
            Model = vehicle?.Model ?? Clean(raw.Model),
            Trim = Clean(raw.Trim),
            Year = year,
            Kilometers = ListingValueParser.ParseKilometers(raw.KilometersText),
            Transmission = ListingValueParser.ParseTransmission(raw.TransmissionText),
            FuelType = ListingValueParser.ParseFuelType(raw.FuelTypeText),
            BodyType = Clean(raw.BodyType),
            Color = Clean(raw.Color),
            Price = price,
            IsNegotiable = parsedPrice.IsNegotiable || ListingValueParser.IsNegotiable(raw.NegotiableText),
            GovernorateId = location?.GovernorateId,
            Governorate = location?.Governorate,
            CityId = location?.CityId,
            City = location?.City,
            SellerType = ListingValueParser.ParseSellerType(raw.SellerTypeText),
            ImageUrl = UrlNormalizer.Normalize(raw.ImageUrl) != null ? raw.ImageUrl!.Trim() : null,
            PriceText = Clean(raw.PriceText) ?? (raw.PriceValue.HasValue ? $"{raw.PriceValue} {raw.PriceCurrency}".Trim() : null),
            KilometersText = Clean(raw.KilometersText),
            YearText = Clean(raw.YearText),
            LocationText = Clean(JoinLocation(raw)),
            RawJson = raw.RawJson
        };
    }

    private static string? JoinLocation(RawListing raw)
    {
        var parts = new[] { raw.LocationText, raw.CityText, raw.GovernorateText };
        var joined = string.Join(" | ", Array.FindAll(parts, p => !string.IsNullOrWhiteSpace(p)));
        return joined.Length == 0 ? null : joined;
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
