using CarRadar.Listings;
using CarRadar.Scraping;
using Shouldly;
using Xunit;

namespace CarRadar.Normalization;

public class ListingNormalizerTests
{
    private static ListingSnapshot? Normalize(RawListing raw) =>
        ListingNormalizer.Normalize(raw, TestLookups.Locations, TestLookups.Vehicles, currentYear: 2026);

    [Fact]
    public void Maps_a_typical_arabic_ad()
    {
        var snapshot = Normalize(new RawListing
        {
            ExternalId = "123",
            SourceUrl = "https://www.biddex.com/ar/cars/used/123?utm_source=x",
            Title = "هيونداي النترا 2016 فبريكة",
            PriceValue = 450000,
            PriceCurrency = "EGP",
            KilometersText = "١٢٠ ألف كم",
            TransmissionText = "أوتوماتيك",
            FuelTypeText = "بنزين",
            LocationText = "التجمع الخامس، القاهرة",
            SellerTypeText = "فرد",
            ImageUrl = "https://cdn.biddex.com/img/123.jpg"
        });

        snapshot.ShouldNotBeNull();
        snapshot.EffectiveExternalId.ShouldBe("123");
        snapshot.SourceUrl.ShouldBe("https://www.biddex.com/ar/cars/used/123?utm_source=x");
        snapshot.Make.ShouldBe("Hyundai");
        snapshot.Model.ShouldBe("Elantra");
        snapshot.Year.ShouldBe(2016);
        snapshot.Kilometers.ShouldBe(120000);
        snapshot.Price.ShouldBe(450000);
        snapshot.Transmission.ShouldBe(TransmissionType.Automatic);
        snapshot.FuelType.ShouldBe(FuelType.Gasoline);
        snapshot.Governorate.ShouldBe("Cairo");
        snapshot.City.ShouldBe("New Cairo");
        snapshot.SellerType.ShouldBe(SellerType.Individual);
        snapshot.ImageUrl.ShouldBe("https://cdn.biddex.com/img/123.jpg");
        snapshot.LocationText.ShouldBe("التجمع الخامس، القاهرة");
    }

    [Fact]
    public void Keeps_raw_text_and_stores_null_when_values_cannot_be_parsed()
    {
        var snapshot = Normalize(new RawListing
        {
            SourceUrl = "https://www.carsemsar.com/en/listing/42",
            Title = "Great car",
            Make = "Zotye",
            Model = "T600",
            PriceText = "Call for price",
            KilometersText = "100,000 - 109,999 km",
            YearText = "2015/2016",
            LocationText = "Somewhere nice"
        });

        snapshot.ShouldNotBeNull();
        snapshot.Price.ShouldBeNull();
        snapshot.PriceText.ShouldBe("Call for price");
        snapshot.Kilometers.ShouldBeNull();
        snapshot.KilometersText.ShouldBe("100,000 - 109,999 km");
        snapshot.Year.ShouldBeNull();
        snapshot.YearText.ShouldBe("2015/2016");
        snapshot.GovernorateId.ShouldBeNull();
        snapshot.LocationText.ShouldBe("Somewhere nice");
        // Unknown to the alias table: kept exactly as the source wrote it.
        snapshot.Make.ShouldBe("Zotye");
        snapshot.Model.ShouldBe("T600");
    }

    [Fact]
    public void Does_not_take_the_year_from_the_title_when_the_year_field_is_unreadable()
    {
        var snapshot = Normalize(new RawListing
        {
            SourceUrl = "https://example.com/ad/1",
            Title = "Elantra 2016",
            YearText = "غير محدد"
        });

        snapshot!.Year.ShouldBeNull();
    }

    [Fact]
    public void Rejects_foreign_currency_from_structured_data()
    {
        var snapshot = Normalize(new RawListing
        {
            SourceUrl = "https://example.com/ad/1",
            PriceValue = 15000,
            PriceCurrency = "USD"
        });

        snapshot!.Price.ShouldBeNull();
        snapshot.PriceText.ShouldBe("15000 USD");
    }

    [Fact]
    public void Uses_the_url_hash_when_the_site_has_no_id()
    {
        var a = Normalize(new RawListing { SourceUrl = "https://www.facebook.com/marketplace/item/987/?ref=feed" })!;
        var b = Normalize(new RawListing { SourceUrl = "https://m.facebook.com/marketplace/item/987" })!;

        a.ExternalId.ShouldBeNull();
        a.EffectiveExternalId.ShouldStartWith(ListingConsts.UrlHashExternalIdPrefix);
        a.EffectiveExternalId.ShouldBe(b.EffectiveExternalId);
    }

    [Theory]
    [InlineData("/ar/cars/123")]
    [InlineData("")]
    public void Skips_ads_without_an_absolute_url(string url)
    {
        Normalize(new RawListing { SourceUrl = url }).ShouldBeNull();
    }
}
