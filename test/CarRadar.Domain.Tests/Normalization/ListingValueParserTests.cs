using CarRadar.Listings;
using Shouldly;
using Xunit;

namespace CarRadar.Normalization;

public class ListingValueParserTests
{
    [Theory]
    [InlineData("450,000", 450000)]
    [InlineData("450000", 450000)]
    [InlineData("٤٥٠ ألف", 450000)]
    [InlineData("٤٥٠ الف جنيه", 450000)]
    [InlineData("٤٥٠٬٠٠٠ ج.م", 450000)]
    [InlineData("٤٥٠٠٠٠", 450000)]
    [InlineData("450K", 450000)]
    [InlineData("450k EGP", 450000)]
    [InlineData("EGP 450,000", 450000)]
    [InlineData("450,000 EGP", 450000)]
    [InlineData("1,250,000.00 L.E", 1250000)]
    [InlineData("1.2 مليون", 1200000)]
    [InlineData("١٫٢ مليون جنيه", 1200000)]
    [InlineData("2 million", 2000000)]
    [InlineData("450.000", 450000)]
    [InlineData("450 000 جنيه", 450000)]
    [InlineData("السعر: 385 ألف", 385000)]
    public void ParsePrice_reads_common_formats(string text, int expected)
    {
        ListingValueParser.ParsePrice(text).Value.ShouldBe(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("اتصل للسعر")]
    [InlineData("Price on request")]
    [InlineData("450")]                       // no unit: 450 EGP is not a car price, and we don't assume "thousand"
    [InlineData("$15,000")]
    [InlineData("15,000 دولار")]
    [InlineData("مقدم 100 ألف")]
    [InlineData("قسط شهري 12,000")]
    [InlineData("400,000 - 450,000")]
    [InlineData("مليون")]
    [InlineData("500,000,000")]
    public void ParsePrice_returns_null_instead_of_guessing(string? text)
    {
        ListingValueParser.ParsePrice(text).Value.ShouldBeNull();
    }

    [Theory]
    [InlineData("450,000 قابل للتفاوض", true)]
    [InlineData("٤٥٠ ألف للتفاوض", true)]
    [InlineData("450,000 EGP Negotiable", true)]
    [InlineData("450,000 EGP", false)]
    public void ParsePrice_detects_negotiable(string text, bool negotiable)
    {
        var result = ListingValueParser.ParsePrice(text);
        result.Value.ShouldBe(450000);
        result.IsNegotiable.ShouldBe(negotiable);
    }

    [Theory]
    [InlineData(450000, null, 450000)]
    [InlineData(450000, "EGP", 450000)]
    [InlineData(450000, "ج.م", 450000)]
    [InlineData(15000, "USD", null)]
    [InlineData(1000, "EGP", null)]
    public void ValidatePrice_checks_currency_and_bounds(double value, string? currency, int? expected)
    {
        ListingValueParser.ValidatePrice((decimal)value, currency).ShouldBe(expected);
    }

    [Theory]
    [InlineData("120,000 km", 120000)]
    [InlineData("120000", 120000)]
    [InlineData("١٢٠ ألف كم", 120000)]
    [InlineData("١٢٠٠٠٠ كيلو", 120000)]
    [InlineData("120K km", 120000)]
    [InlineData("120k", 120000)]
    [InlineData("85,500 Kilometers", 85500)]
    [InlineData("0 km", 0)]
    [InlineData("زيرو", 0)]
    [InlineData("Zero", 0)]
    public void ParseKilometers_reads_common_formats(string text, int expected)
    {
        ListingValueParser.ParseKilometers(text).ShouldBe(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("غير محدد")]
    [InlineData("100,000 - 109,999 km")]
    [InlineData("200,000+ km")]
    [InlineData("أكثر من 200 ألف")]
    [InlineData("3,000,000 km")]
    public void ParseKilometers_returns_null_for_ranges_and_unknowns(string? text)
    {
        ListingValueParser.ParseKilometers(text).ShouldBeNull();
    }

    [Theory]
    [InlineData("2015", 2015)]
    [InlineData("موديل ٢٠١٨", 2018)]
    [InlineData("Hyundai Elantra 2016 for sale", 2016)]
    [InlineData("2027", 2027)]
    public void ParseYear_reads_one_plausible_year(string text, int expected)
    {
        ListingValueParser.ParseYear(text, currentYear: 2026).ShouldBe(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("2015/2016")]
    [InlineData("1940")]
    [InlineData("2028")]
    [InlineData("موديل 15")]
    public void ParseYear_returns_null_when_unclear(string? text)
    {
        ListingValueParser.ParseYear(text, currentYear: 2026).ShouldBeNull();
    }

    [Theory]
    [InlineData("أوتوماتيك", TransmissionType.Automatic)]
    [InlineData("اوتوماتيك", TransmissionType.Automatic)]
    [InlineData("Automatic", TransmissionType.Automatic)]
    [InlineData("CVT", TransmissionType.Automatic)]
    [InlineData("مانيوال", TransmissionType.Manual)]
    [InlineData("ناقل حركة عادي", TransmissionType.Manual)]
    [InlineData("Manual", TransmissionType.Manual)]
    [InlineData(null, null)]
    [InlineData("غير معروف", null)]
    public void ParseTransmission(string? text, TransmissionType? expected)
    {
        ListingValueParser.ParseTransmission(text).ShouldBe(expected);
    }

    [Theory]
    [InlineData("بنزين", FuelType.Gasoline)]
    [InlineData("Benzine", FuelType.Gasoline)]
    [InlineData("سولار", FuelType.Diesel)]
    [InlineData("Diesel", FuelType.Diesel)]
    [InlineData("غاز طبيعي", FuelType.NaturalGas)]
    [InlineData("هايبرد", FuelType.Hybrid)]
    [InlineData("Hybrid (petrol)", FuelType.Hybrid)]
    [InlineData("كهرباء", FuelType.Electric)]
    [InlineData("بنزين / غاز", null)]
    [InlineData("Chevrolet", null)]
    public void ParseFuelType(string? text, FuelType? expected)
    {
        ListingValueParser.ParseFuelType(text).ShouldBe(expected);
    }

    [Theory]
    [InlineData("معرض", SellerType.Dealer)]
    [InlineData("تاجر", SellerType.Dealer)]
    [InlineData("Dealer", SellerType.Dealer)]
    [InlineData("فرد", SellerType.Individual)]
    [InlineData("Individual", SellerType.Individual)]
    [InlineData(null, null)]
    public void ParseSellerType(string? text, SellerType? expected)
    {
        ListingValueParser.ParseSellerType(text).ShouldBe(expected);
    }
}
