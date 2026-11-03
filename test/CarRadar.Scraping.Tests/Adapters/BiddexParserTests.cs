using System;
using System.Linq;
using CarRadar.Fixtures;
using CarRadar.Listings;
using CarRadar.Normalization;
using CarRadar.Scraping.Adapters.Biddex;
using Shouldly;
using Xunit;

namespace CarRadar.Adapters;

public class BiddexParserTests
{
    private static readonly Uri Page1 = new("https://www.biddex.com/ar/cars/used");
    private static readonly Uri AdUrl = new("https://www.biddex.com/ar/product/bmw-bmw-318i-exclusive-5-2017-black-gasoline-13096/details");

    [Fact]
    public void List_page_yields_only_the_results_grid()
    {
        var links = BiddexParser.ParseListPage(Fixture.Read("Biddex/list-page-1.html"), Page1);

        // Not the featured strip, not the model-group links, not WhatsApp; tracking query dropped, repeats merged.
        links.Select(l => l.AbsoluteUri).ShouldBe(new[]
        {
            "https://www.biddex.com/ar/product/bmw-bmw-318i-exclusive-5-2017-black-gasoline-13096/details",
            "https://www.biddex.com/ar/product/opel-opel-astra-enjoy-1-2020-black-gasoline-7070/details",
            "https://www.biddex.com/ar/product/renault-renault-fluence-pe-2011-gray-gasoline-9624/details"
        });
    }

    [Fact]
    public void Page_past_the_end_has_no_results()
    {
        BiddexParser.ParseListPage(Fixture.Read("Biddex/list-past-end.html"), new Uri(Page1, "?page=99")).ShouldBeEmpty();
    }

    [Fact]
    public void Ad_page_is_read_from_its_json_ld()
    {
        var raw = BiddexParser.ParseDetailPage(Fixture.Read("Biddex/detail-13096.html"), AdUrl);

        raw.ShouldNotBeNull();
        raw.ExternalId.ShouldBe("13096");
        raw.SourceUrl.ShouldBe(AdUrl.AbsoluteUri);
        raw.Title.ShouldBe("بي ام دبليو 318i 2017 اكسكلوسف أسود أوتوماتيك");
        raw.Make.ShouldBe("بي ام دبليو");
        raw.Model.ShouldBe("318i");
        raw.Trim.ShouldBe("اكسكلوسف");
        raw.PriceValue.ShouldBe(1400000m);
        raw.PriceCurrency.ShouldBe("EGP");
        raw.YearText.ShouldBe("٢٠١٧");
        raw.KilometersText.ShouldBe("159000");
        raw.TransmissionText.ShouldBe("أوتوماتيك");
        raw.FuelTypeText.ShouldBe("بنزين");
        raw.BodyType.ShouldBe("سيدان");
        raw.Color.ShouldBe("أسود");
        raw.SellerTypeText.ShouldBe("owner");
        raw.ImageUrl.ShouldBe("https://cdn.biddex.com/media/219299/conversions/01M6ESD3TSWGQXFYKJWPAYX5ZX-home_main_image.jpg");
        // Biddex shows no location on the ad page, so none is invented.
        raw.LocationText.ShouldBeNull();
        raw.GovernorateText.ShouldBeNull();
        raw.CityText.ShouldBeNull();

        raw.RawJson.ShouldNotBeNull();
        raw.RawJson.ShouldContain("mileageFromOdometer");
        raw.RawJson.ShouldNotContain("\"seller\"");
        raw.RawJson.ShouldNotContain("\"image\"");
    }

    [Fact]
    public void Ad_page_normalizes_end_to_end()
    {
        var raw = BiddexParser.ParseDetailPage(Fixture.Read("Biddex/detail-13096.html"), AdUrl)!;

        var listing = ListingNormalizer.Normalize(raw, TestLookups.Locations, TestLookups.Vehicles, currentYear: 2026);

        listing.ShouldNotBeNull();
        listing.ExternalId.ShouldBe("13096");
        listing.Make.ShouldBe("BMW");
        listing.Year.ShouldBe(2017);
        listing.Price.ShouldBe(1400000m);
        listing.Kilometers.ShouldBe(159000);
        listing.Transmission.ShouldBe(TransmissionType.Automatic);
        listing.FuelType.ShouldBe(FuelType.Gasoline);
        listing.SellerType.ShouldBe(SellerType.Individual);
        listing.GovernorateId.ShouldBeNull();
        listing.UrlHash.Length.ShouldBe(64);
    }

    [Fact]
    public void A_price_range_is_not_taken_as_the_price()
    {
        var html = Page("""
            {"@type":"Car","name":"Opel Astra 2020","model":"Astra",
             "offers":{"@type":"AggregateOffer","lowPrice":450000,"highPrice":700000,"priceCurrency":"EGP"}}
            """);

        var raw = BiddexParser.ParseDetailPage(html, AdUrl)!;

        raw.PriceValue.ShouldBeNull();
        raw.PriceText.ShouldBeNull();
        raw.RawJson!.ShouldContain("lowPrice");
    }

    [Fact]
    public void Mileage_in_miles_is_not_put_in_the_km_field()
    {
        var html = Page("""
            {"@type":"Car","name":"x","mileageFromOdometer":{"@type":"QuantitativeValue","value":50000,"unitCode":"SMI"}}
            """);

        BiddexParser.ParseDetailPage(html, AdUrl)!.KilometersText.ShouldBeNull();
    }

    [Fact]
    public void A_page_without_car_data_gives_nothing()
    {
        BiddexParser.ParseDetailPage("<html><body>Not found</body></html>", AdUrl).ShouldBeNull();
        BiddexParser.ParseDetailPage(Page("{ broken json"), AdUrl).ShouldBeNull();
    }

    [Theory]
    [InlineData("https://www.biddex.com/ar/product/kia-kia-sportage-kia-1-2021-silver-gasoline-7726/details", "7726")]
    [InlineData("https://biddex.com/product/bmw-bmw-318i-exclusive-5-2017-black-gasoline-13096/details", "13096")]
    [InlineData("https://www.biddex.com/ar/product/x-1/pay/2", null)]
    [InlineData("https://www.biddex.com/ar/cars/used/bmw/bmw-318i", null)]
    public void External_id_comes_from_the_ad_url(string url, string? expected)
    {
        BiddexParser.ExternalIdFromUrl(new Uri(url)).ShouldBe(expected);
    }

    private static string Page(string jsonLd) =>
        $"<html><head><script type=\"application/ld+json\">{jsonLd}</script></head><body></body></html>";
}
