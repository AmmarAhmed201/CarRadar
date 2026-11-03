using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CarRadar.Fixtures;
using CarRadar.Listings;
using CarRadar.Normalization;
using CarRadar.Scraping;
using CarRadar.Scraping.Adapters.CarSemsar;
using CarRadar.Sources;
using Shouldly;
using Xunit;

namespace CarRadar.Adapters;

public class CarSemsarTests
{
    private const string Base = "https://www.carsemsar.com/en/egypt";
    private static readonly Uri Camry = new("https://www.carsemsar.com/en/egypt/listing/2015-toyota-camry-gl-8317916191417928");

    [Fact]
    public void Search_page_yields_the_ad_links()
    {
        var links = CarSemsarParser.ParseSearchPage(Fixture.Read("CarSemsar/search-page-1.html"), new Uri(Base + "/search?page=1"));

        links.Select(l => l.AbsoluteUri).ShouldBe(new[]
        {
            "https://www.carsemsar.com/en/egypt/listing/2026-hyundai-elantra-8967249403427569",
            "https://www.carsemsar.com/en/egypt/listing/2021-chery-tiggo-15-8963404573344454",
            "https://www.carsemsar.com/en/egypt/listing/2013-toyota-corolla-xli-16-8957464202313897"
        }, ignoreOrder: true);
    }

    [Fact]
    public void Page_past_the_end_has_no_ads()
    {
        CarSemsarParser.ParseSearchPage(Fixture.Read("CarSemsar/search-past-end.html"), new Uri(Base + "/search?page=999")).ShouldBeEmpty();
    }

    [Fact]
    public void Ad_page_is_read_from_its_label_value_pairs()
    {
        var raw = CarSemsarParser.ParseListingPage(Fixture.Read("CarSemsar/listing-8317916191417928.html"), Camry);

        raw.ShouldNotBeNull();
        raw.ExternalId.ShouldBe("8317916191417928");
        raw.Title.ShouldBe("2015 Toyota Camry GL");
        raw.PriceText.ShouldBe("EGP 150,000");
        raw.KilometersText.ShouldBe("300,000 KM");
        raw.TransmissionText.ShouldBe("Automatic");
        raw.FuelTypeText.ShouldBe("Gasoline");
        raw.BodyType.ShouldBe("Saloon / Sedan");
        raw.SellerTypeText.ShouldBe("Private");
        raw.LocationText.ShouldBe("Cairo");
        raw.ImageUrl.ShouldNotBeNull().ShouldStartWith("https://carsemsar.s3.amazonaws.com/");
        raw.RawJson.ShouldNotBeNull().ShouldContain("20-09-2022"); // the "Updated" date is kept for reference
        raw.RawJson.ShouldNotContain("+200000000000");
    }

    [Fact]
    public void Ad_page_normalizes_end_to_end()
    {
        var raw = CarSemsarParser.ParseListingPage(Fixture.Read("CarSemsar/listing-8317916191417928.html"), Camry)!;

        var listing = ListingNormalizer.Normalize(raw, TestLookups.Locations, TestLookups.Vehicles, currentYear: 2026)!;

        listing.Make.ShouldBe("Toyota");
        listing.Model.ShouldBe("Camry");
        listing.Year.ShouldBe(2015);
        listing.Price.ShouldBe(150000);
        listing.Kilometers.ShouldBe(300000);
        listing.Transmission.ShouldBe(TransmissionType.Automatic);
        listing.FuelType.ShouldBe(FuelType.Gasoline);
        listing.SellerType.ShouldBe(SellerType.Individual);
        listing.Governorate.ShouldBe("Cairo");
        listing.City.ShouldBeNull();
    }

    [Fact]
    public void A_page_that_is_not_an_ad_gives_nothing()
    {
        CarSemsarParser.ParseListingPage("<html><body><h2>Not found</h2></body></html>", Camry).ShouldBeNull();
    }

    [Fact]
    public async Task Walks_search_pages_and_opens_every_ad()
    {
        var site = new FakeSite();
        site.Pages[Base + "/search?page=1"] = () => Fixture.Read("CarSemsar/search-page-1.html");
        site.Pages[Base + "/search?page=2"] = () => Fixture.Read("CarSemsar/search-past-end.html");
        foreach (var url in CarSemsarParser.ParseSearchPage(Fixture.Read("CarSemsar/search-page-1.html"), new Uri(Base)))
        {
            site.Pages[url.AbsoluteUri] = () => Fixture.Read("CarSemsar/listing-8317916191417928.html");
        }

        var options = new SourceOptions { SourceName = SourceNames.CarSemsar, BaseUrl = Base, MaxPages = 30 };
        var ads = await new CarSemsarAdapter(site).FetchAsync(options, CancellationToken.None);

        ads.Count.ShouldBe(3);
        ads.ShouldAllBe(a => a.PriceText == "EGP 150,000");
        options.Progress.ReachedEnd.ShouldBeTrue();
        options.Progress.PagesFetched.ShouldBe(5);
    }
}
