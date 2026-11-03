using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CarRadar.Fixtures;
using CarRadar.Listings;
using CarRadar.Normalization;
using CarRadar.Scraping;
using CarRadar.Scraping.Adapters.ContactCars;
using CarRadar.Scraping.Adapters.Dubizzle;
using CarRadar.Scraping.Adapters.Hatla2ee;
using CarRadar.Scraping.Http;
using CarRadar.Sources;
using Shouldly;
using Xunit;

namespace CarRadar.Adapters;

/// <summary>Hatla2ee, ContactCars and Dubizzle read everything from their result pages.</summary>
public class ListOnlyAdapterTests
{
    private const string Hatla2eeBase = "https://eg.hatla2ee.com/en/car";
    private const string ContactCarsBase = "https://www.contactcars.com/en/used-cars";
    private const string DubizzleBase = "https://www.dubizzle.com.eg/en/vehicles/cars-for-sale/";

    [Fact]
    public void Hatla2ee_cards_are_read_from_the_page_payload()
    {
        var ads = Hatla2eeParser.ParseResultPage(Fixture.Read("Hatla2ee/page-1.html"), new Uri(Hatla2eeBase));

        ads.Count.ShouldBe(3); // the rental card is left out
        ads.ShouldNotContain(a => a.ExternalId == "9999999");

        var first = ads[0];
        first.ExternalId.ShouldBe("7316693");
        first.SourceUrl.ShouldBe("https://eg.hatla2ee.com/en/car/mercedes/c-180/7316693");
        first.Title.ShouldBe("Mercedes C 180 2013");
        first.Make.ShouldBe("Mercedes");
        first.Model.ShouldBe("C 180");
        first.YearText.ShouldBe("2013");
        first.KilometersText.ShouldBe("185,000 km");
        first.FuelTypeText.ShouldBe("بنزين"); // not the English "Gas"
        first.PriceValue.ShouldBe(1250000m);
        first.PriceCurrency.ShouldBe("EGP");
        first.GovernorateText.ShouldBe("Cairo");
        first.CityText.ShouldBe("Heliopolis");
        first.LocationText.ShouldBe("Heliopolis, Cairo");
        first.RawJson.ShouldNotBeNull().ShouldNotContain("profile_image");
    }

    [Fact]
    public void Hatla2ee_card_normalizes_end_to_end()
    {
        var raw = Hatla2eeParser.ParseResultPage(Fixture.Read("Hatla2ee/page-1.html"), new Uri(Hatla2eeBase))[0];

        var listing = ListingNormalizer.Normalize(raw, TestLookups.Locations, TestLookups.Vehicles, currentYear: 2026)!;

        listing.Make.ShouldBe("Mercedes-Benz");
        listing.Model.ShouldBe("C-Class");
        listing.Year.ShouldBe(2013);
        listing.Kilometers.ShouldBe(185000);
        listing.FuelType.ShouldBe(FuelType.Gasoline);
        listing.Transmission.ShouldBe(TransmissionType.Automatic);
        listing.Price.ShouldBe(1250000m);
        listing.Governorate.ShouldBe("Cairo");
        listing.City.ShouldBe("Heliopolis");
    }

    [Fact]
    public void Hatla2ee_page_without_cards_is_empty()
    {
        Hatla2eeParser.ParseResultPage(Fixture.Read("Hatla2ee/page-empty.html"), new Uri(Hatla2eeBase + "/page/999")).ShouldBeEmpty();
    }

    [Theory]
    [InlineData(1, Hatla2eeBase)]
    [InlineData(2, Hatla2eeBase + "/page/2")]
    [InlineData(728, Hatla2eeBase + "/page/728")]
    public void Hatla2ee_page_urls(int page, string expected)
    {
        Hatla2eeAdapter.PageUri(new Uri(Hatla2eeBase), page).AbsoluteUri.ShouldBe(expected);
    }

    [Fact]
    public async Task Hatla2ee_walk_needs_no_ad_pages()
    {
        var site = new FakeSite();
        site.Pages[Hatla2eeBase] = () => Fixture.Read("Hatla2ee/page-1.html");
        site.Pages[Hatla2eeBase + "/page/2"] = () => Fixture.Read("Hatla2ee/page-empty.html");
        var options = new SourceOptions { SourceName = SourceNames.Hatla2ee, BaseUrl = Hatla2eeBase, MaxPages = 800 };

        var ads = await new Hatla2eeAdapter(site).FetchAsync(options, CancellationToken.None);

        ads.Count.ShouldBe(3);
        options.Progress.ReachedEnd.ShouldBeTrue();
        site.Requested.ShouldBe(new[] { Hatla2eeBase, Hatla2eeBase + "/page/2" });
    }

    [Fact]
    public void ContactCars_cars_are_read_from_the_item_list()
    {
        var ads = ContactCarsParser.ParseResultPage(Fixture.Read("ContactCars/page-1.html"), new Uri(ContactCarsBase));

        ads.Count.ShouldBe(3);
        var first = ads[0];
        first.ExternalId.ShouldBe("a705cc3141ab");
        first.SourceUrl.ShouldBe("https://www.contactcars.com/en/used-cars/bmw-520i/a705cc3141ab");
        first.Make.ShouldBe("BMW");
        first.Model.ShouldBe("520i");
        first.YearText.ShouldBe("2014");
        first.KilometersText.ShouldBe("145000");
        first.PriceValue.ShouldBe(1400000m);
        // Not on the result page, so not invented.
        first.LocationText.ShouldBeNull();
        first.TransmissionText.ShouldBeNull();
    }

    [Fact]
    public void ContactCars_page_past_the_end_is_empty()
    {
        ContactCarsParser.ParseResultPage(Fixture.Read("ContactCars/page-empty.html"), new Uri(ContactCarsBase + "?page=99")).ShouldBeEmpty();
    }

    [Fact]
    public async Task ContactCars_walk()
    {
        var site = new FakeSite();
        site.Pages[ContactCarsBase] = () => Fixture.Read("ContactCars/page-1.html");
        site.Pages[ContactCarsBase + "?page=2"] = () => Fixture.Read("ContactCars/page-empty.html");
        var options = new SourceOptions { SourceName = SourceNames.ContactCars, BaseUrl = ContactCarsBase, MaxPages = 100 };

        var ads = await new ContactCarsAdapter(site).FetchAsync(options, CancellationToken.None);

        ads.Count.ShouldBe(3);
        options.Progress.ReachedEnd.ShouldBeTrue();
    }

    [Fact]
    public async Task Dubizzle_security_check_fails_the_run_as_blocked()
    {
        var site = new FakeSite();
        site.Pages[DubizzleBase] = () => throw new SourceBlockedException(
            "www.dubizzle.com.eg answered HTTP 503 ('Security check | Dubizzle') to the headless browser; not bypassed.");

        var ex = await Should.ThrowAsync<SourceBlockedException>(() =>
            new DubizzleAdapter(site).FetchAsync(new SourceOptions { SourceName = SourceNames.Dubizzle, BaseUrl = DubizzleBase }, CancellationToken.None));

        ex.Message.ShouldContain("Security check");
        site.Requested.ShouldBe(new[] { DubizzleBase });
    }

    [Fact]
    public async Task Dubizzle_reads_json_ld_cars_if_the_page_is_served()
    {
        var site = new FakeSite();
        site.Pages[DubizzleBase] = () => """
            <html><head><script type="application/ld+json">
            {"@context":"https://schema.org","@type":"ItemList","itemListElement":[
              {"@type":"ListItem","position":1,"item":{"@type":"Car","name":"Kia Cerato 2019","url":"https://www.dubizzle.com.eg/en/ad/kia-cerato-2019-ID123.html",
               "brand":{"@type":"Brand","name":"Kia"},"model":"Cerato","vehicleModelDate":"2019",
               "offers":{"@type":"Offer","price":"650000","priceCurrency":"EGP"}}}]}
            </script></head><body></body></html>
            """;
        site.Pages[DubizzleBase + "?page=2"] = () => "<html><body>no results</body></html>";

        var options = new SourceOptions { SourceName = SourceNames.Dubizzle, BaseUrl = DubizzleBase };
        var ads = await new DubizzleAdapter(site).FetchAsync(options, CancellationToken.None);

        ads.Single().PriceValue.ShouldBe(650000m);
        options.Progress.ReachedEnd.ShouldBeTrue();
    }
}
