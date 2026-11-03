using Shouldly;
using Xunit;

namespace CarRadar.Normalization;

public class LookupIndexTests
{
    [Theory]
    [InlineData("التجمع الخامس، القاهرة", "Cairo", "New Cairo")]
    [InlineData("التجمع", "Cairo", "New Cairo")]
    [InlineData("New Cairo", "Cairo", "New Cairo")]
    [InlineData("5th Settlement", "Cairo", "New Cairo")]
    [InlineData("6 October", "Giza", "6th of October City")]
    [InlineData("6th of October, Giza", "Giza", "6th of October City")]
    [InlineData("اكتوبر", "Giza", "6th of October City")]
    [InlineData("مدينة ٦ أكتوبر", "Giza", "6th of October City")]
    [InlineData("حدائق أكتوبر", "Giza", "Hadayek October")]
    [InlineData("الشيخ زايد - الجيزة", "Giza", "Sheikh Zayed")]
    [InlineData("Nasr City, Cairo", "Cairo", "Nasr City")]
    [InlineData("مدينة نصر", "Cairo", "Nasr City")]
    [InlineData("العاشر من رمضان", "Sharqia", "10th of Ramadan City")]
    [InlineData("Smouha, Alexandria", "Alexandria", "Smouha")]
    [InlineData("المطرية، القاهرة", "Cairo", "El Matareya")]
    [InlineData("المنصورة", "Dakahlia", "Mansoura")]
    [InlineData("Shubra El Kheima", "Qalyubia", "Shubra El Kheima")]
    public void Location_resolves_city_and_governorate(string text, string governorate, string city)
    {
        var match = TestLookups.Locations.Match(text);
        match.ShouldNotBeNull();
        match.Governorate.ShouldBe(governorate);
        match.City.ShouldBe(city);
    }

    [Theory]
    [InlineData("Giza", "Giza")]
    [InlineData("الجيزة", "Giza")]
    [InlineData("دمياط", "Damietta")]          // same name as its capital: we only know the governorate
    [InlineData("Alex", "Alexandria")]
    [InlineData("Nasr City, Heliopolis", "Cairo")] // two cities, one governorate
    public void Location_falls_back_to_governorate(string text, string governorate)
    {
        var match = TestLookups.Locations.Match(text);
        match.ShouldNotBeNull();
        match.Governorate.ShouldBe(governorate);
        match.City.ShouldBeNull();
    }

    [Theory]
    [InlineData("المطرية")]          // Cairo and Dakahlia both have one
    [InlineData("Cairo, Giza")]
    [InlineData("Dubai Marina")]
    [InlineData("")]
    public void Location_returns_null_when_ambiguous_or_unknown(string text)
    {
        TestLookups.Locations.Match(text).ShouldBeNull();
    }

    [Fact]
    public void Location_combines_separate_fields()
    {
        var match = TestLookups.Locations.Match("Giza", "Sheikh Zayed", null);
        match.ShouldNotBeNull();
        match.City.ShouldBe("Sheikh Zayed");
    }

    [Theory]
    [InlineData(null, null, "هيونداي النترا 2016", "Hyundai", "Elantra")]
    [InlineData("Hyundai", "Elantra", null, "Hyundai", "Elantra")]
    [InlineData("هيونداى", "إلنترا", null, "Hyundai", "Elantra")]
    [InlineData(null, null, "النترا HD فبريكة", "Hyundai", "Elantra")]
    [InlineData("شيفروليه", "لانوس", null, "Chevrolet", "Lanos")]
    [InlineData("Daewoo", "Lanos", null, "Daewoo", "Lanos")]
    [InlineData("Fiat", null, "فيات 128 موديل 1990", "Fiat", "128")]
    [InlineData(null, null, "Kia Cerato 2019", "Kia", "Cerato")]
    [InlineData("Honda", "City", null, "Honda", "City")]
    [InlineData(null, null, "بيجو 301 للبيع", "Peugeot", "301")]
    [InlineData(null, null, "Mercedes C180 2012", "Mercedes-Benz", "C-Class")]
    [InlineData(null, null, "جيب شيروكي 2008", "Jeep", "Cherokee")]  // the model exists under one make only
    // Spellings seen on Biddex (2026-11-03).
    [InlineData("رينو", "فلوينس", null, "Renault", "Fluence")]
    [InlineData("رينو", "لوجن", null, "Renault", "Logan")]
    [InlineData(" مرسيدس بنز ", "ب 200", null, "Mercedes-Benz", "B-Class")]
    [InlineData(" لاند روفر ", null, "لاند روفر  رانج روفر 2016 لاكشري أسود أوتوماتيك", "Land Rover", "Range Rover")]
    [InlineData("شيري", "تيجو 3", null, "Chery", "Tiggo")]
    // Titles seen on CarSemsar (2026-11-04).
    [InlineData(null, null, "2024 Jaguar F-PACE 2.5T", "Jaguar", "F-Pace")]
    [InlineData(null, null, "2008 Jaguar X-Type 2.5", "Jaguar", "X-Type")]
    // Models seen on ContactCars (2026-11-04).
    [InlineData("Mercedes", "E 250", null, "Mercedes-Benz", "E-Class")]
    [InlineData("Mercedes", "E300", null, "Mercedes-Benz", "E-Class")]
    public void Vehicle_resolves_make_and_model(string? make, string? model, string? title, string expectedMake, string expectedModel)
    {
        var match = TestLookups.Vehicles.Match(make, model, title);
        match.ShouldNotBeNull();
        match.Make.ShouldBe(expectedMake);
        match.Model.ShouldBe(expectedModel);
    }

    [Theory]
    [InlineData(null, null, "Honda City 2015", "Honda")]    // "City" is a common word, only trusted in the model field
    [InlineData(null, null, "تويوتا 2010 حالة ممتازة", "Toyota")]
    public void Vehicle_returns_make_only_when_model_is_unclear(string? make, string? model, string title, string expectedMake)
    {
        var match = TestLookups.Vehicles.Match(make, model, title);
        match.ShouldNotBeNull();
        match.Make.ShouldBe(expectedMake);
        match.Model.ShouldBeNull();
    }

    [Theory]
    [InlineData(null, null, "لانوس 2010")]              // Chevrolet or Daewoo
    [InlineData(null, null, "128 for sale")]           // a bare number is not a model
    [InlineData(null, null, "عربية فيها كروز كنترول")]   // cruise control, not a Chevrolet Cruze
    [InlineData(null, null, "جيب 2010 للبيع")]          // "jeep" is said of any SUV, so it is not trusted in a title
    [InlineData("BrandX", "Y", null)]
    public void Vehicle_does_not_guess(string? make, string? model, string? title)
    {
        var match = TestLookups.Vehicles.Match(make, model, title);
        (match?.Model).ShouldBeNull();
    }
}
