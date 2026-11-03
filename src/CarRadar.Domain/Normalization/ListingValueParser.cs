using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using CarRadar.Listings;

namespace CarRadar.Normalization;

public readonly record struct PriceParseResult(decimal? Value, bool IsNegotiable);

/// <summary>
/// Parses the free-text values ads show. Every parser returns null rather than guess: a range,
/// two numbers, another currency, an installment or a value outside sane bounds is "unknown".
/// </summary>
public static partial class ListingValueParser
{
    public const decimal MinPlausiblePriceEgp = 5_000m;
    public const decimal MaxPlausiblePriceEgp = 100_000_000m;
    public const int MaxPlausibleKilometers = 2_000_000;

    private static readonly string[] ForeignCurrencyMarkers =
        { "$", "usd", "دولار", "€", "eur", "يورو", "ريال", "sar", "درهم", "aed" };

    private static readonly string[] NotFullPriceMarkers =
        { "مقدم", "قسط", "اقساط", "تقسيط", "شهري", "down payment", "downpayment", "installment", "monthly", "/month", "per month" };

    private static readonly string[] NegotiableMarkers =
        { "قابل للتفاوض", "للتفاوض", "قابل للفصال", "فيه فصال", "negotiable", "neg." };

    private static readonly string[] NotExactMarkers =
        { "+", "اكثر من", "more than", "over ", "اقل من", "less than", "under ", "حوالي", "approx", "~" };

    public static PriceParseResult ParsePrice(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return new PriceParseResult(null, false);
        }

        var t = ArabicText.Prepare(text);
        var negotiable = ContainsAny(t, NegotiableMarkers);

        if (ContainsAny(t, ForeignCurrencyMarkers) || ContainsAny(t, NotFullPriceMarkers))
        {
            return new PriceParseResult(null, negotiable);
        }

        var value = ParseSingleQuantity(t);
        if (value is null or < MinPlausiblePriceEgp or > MaxPlausiblePriceEgp)
        {
            return new PriceParseResult(null, negotiable);
        }

        return new PriceParseResult(decimal.Round(value.Value, 0, MidpointRounding.AwayFromZero), negotiable);
    }

    /// <summary>Validates a numeric price from structured data (JSON-LD) the same way as parsed text.</summary>
    public static decimal? ValidatePrice(decimal? value, string? currency)
    {
        if (value is null or < MinPlausiblePriceEgp or > MaxPlausiblePriceEgp)
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(currency) && !IsEgp(currency))
        {
            return null;
        }

        return decimal.Round(value.Value, 0, MidpointRounding.AwayFromZero);
    }

    public static bool IsEgp(string currency)
    {
        var c = ArabicText.Fold(currency).Replace(" ", "");
        return c is "egp" or "le" or "جم" or "جنيه" or "جنيه مصري" or "جنيهمصري";
    }

    public static bool IsNegotiable(string? text) =>
        !string.IsNullOrWhiteSpace(text) && ContainsAny(ArabicText.Prepare(text), NegotiableMarkers);

    public static int? ParseKilometers(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var t = ArabicText.Prepare(text);
        if (ContainsAny(t, NotExactMarkers))
        {
            return null;
        }

        if (!t.Any(char.IsDigit))
        {
            // "زيرو" / "zero km" is how brand-new cars are listed.
            return ContainsAny(t, "زيرو", "zero", "صفر") ? 0 : null;
        }

        // Unit words must not be read as multipliers ("120k km": k is the multiplier, the "km" is the unit).
        t = KilometerUnit().Replace(t, " ");

        var value = ParseSingleQuantity(t);
        if (value is null or < 0 or > MaxPlausibleKilometers || value != decimal.Truncate(value.Value))
        {
            return null;
        }

        return (int)value.Value;
    }

    /// <summary>A single model year between 1950 and next year. Two different years ("2015/2016") is unknown.</summary>
    public static int? ParseYear(string? text, int currentYear)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var years = YearToken().Matches(ArabicText.ToLatinDigits(text))
            .Select(m => int.Parse(m.Value, CultureInfo.InvariantCulture))
            .Where(y => y >= ListingConsts.MinYear && y <= currentYear + 1)
            .Distinct()
            .ToList();

        return years.Count == 1 ? years[0] : null;
    }

    public static TransmissionType? ParseTransmission(string? text)
    {
        var t = ArabicText.Fold(text);
        if (t.Length == 0)
        {
            return null;
        }

        var automatic = ContainsAny(t, "اوتوماتيك", "اتوماتيك", "اوتوماتك", "automatic", "auto", "cvt", "dct", "dsg", "tiptronic", "تيبترونيك");
        var manual = ContainsAny(t, "مانيوال", "مانيول", "مانوال", "manual", "عادي", "يدوي", "stick");
        return automatic == manual ? null : automatic ? TransmissionType.Automatic : TransmissionType.Manual;
    }

    public static FuelType? ParseFuelType(string? text)
    {
        var t = ArabicText.Fold(text);
        if (t.Length == 0)
        {
            return null;
        }

        // A hybrid always also burns petrol, so "hybrid" wins over "benzine".
        if (ContainsAny(t, "هايبرد", "هايبريد", "hybrid"))
        {
            return FuelType.Hybrid;
        }

        var found = new List<FuelType>();
        if (ContainsAny(t, "بنزين", "benzine", "benzin", "gasoline", "petrol", "gas oline"))
        {
            found.Add(FuelType.Gasoline);
        }

        if (ContainsAny(t, "سولار", "ديزل", "diesel"))
        {
            found.Add(FuelType.Diesel);
        }

        if (ContainsAny(t, "غاز طبيعي", "natural gas", "cng") || HasToken(t, "غاز") || HasToken(t, "gas"))
        {
            found.Add(FuelType.NaturalGas);
        }

        if (ContainsAny(t, "كهرباء", "كهربائي", "كهربائيه", "electric") || HasToken(t, "ev"))
        {
            found.Add(FuelType.Electric);
        }

        return found.Count == 1 ? found[0] : null;
    }

    public static SellerType? ParseSellerType(string? text)
    {
        var t = ArabicText.Fold(text);
        if (t.Length == 0)
        {
            return null;
        }

        var dealer = ContainsAny(t, "dealer", "showroom", "معرض", "تاجر", "وكيل", "agency", "business", "شركه");
        var individual = ContainsAny(t, "individual", "private", "owner", "فرد", "مالك", "شخصي", "فردي");
        return dealer == individual ? null : dealer ? SellerType.Dealer : SellerType.Individual;
    }

    /// <summary>
    /// Reads exactly one number with an optional multiplier ("450 الف", "450k", "1.2 مليون", "450,000").
    /// Returns null when there is no number or more than one.
    /// </summary>
    private static decimal? ParseSingleQuantity(string prepared)
    {
        // "1 200 000" → "1200000"; "450 الف" is left alone (no digits after the space).
        var t = SpaceThousands().Replace(prepared, "");

        var matches = Quantity().Matches(t);
        if (matches.Count != 1)
        {
            return null;
        }

        var number = matches[0].Groups["num"].Value;
        var unit = matches[0].Groups["unit"].Value;

        if (unit.Length == 0 && DotThousands().IsMatch(number))
        {
            // "450.000" is the European way of writing 450,000.
            number = number.Replace(".", "");
        }

        if (!decimal.TryParse(number.Replace(",", ""), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value))
        {
            return null;
        }

        return unit switch
        {
            "" => value,
            "k" or "الف" or "الاف" or "thousand" => value * 1_000m,
            _ => value * 1_000_000m
        };
    }

    private static bool ContainsAny(string text, params string[] markers) =>
        markers.Any(m => text.Contains(m, StringComparison.Ordinal));

    private static bool HasToken(string folded, string token) =>
        (" " + folded + " ").Contains(" " + token + " ", StringComparison.Ordinal);

    [GeneratedRegex(@"(?<num>\d{1,3}(?:,\d{3})+(?:\.\d+)?|\d+(?:\.\d+)?)\s*(?<unit>k(?![a-z])|m(?![a-z])|الف|الاف|thousand|مليون|ملايين|million)?")]
    private static partial Regex Quantity();

    [GeneratedRegex(@"^\d{1,3}(?:\.\d{3})+$")]
    private static partial Regex DotThousands();

    [GeneratedRegex(@"(?<=\d) (?=\d{3}(?!\d))")]
    private static partial Regex SpaceThousands();

    [GeneratedRegex(@"kilometers|kilometres|kilometer|kilometre|كيلومتر|كيلو|kms|km|كم")]
    private static partial Regex KilometerUnit();

    [GeneratedRegex(@"(?<!\d)(19|20)\d{2}(?!\d)")]
    private static partial Regex YearToken();
}
