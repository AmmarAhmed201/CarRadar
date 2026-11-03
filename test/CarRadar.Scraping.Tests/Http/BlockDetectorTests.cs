using System;
using CarRadar.Scraping.Http;
using CarRadar.Scraping.Parsing;
using Shouldly;
using Xunit;

namespace CarRadar.Http;

public class BlockDetectorTests
{
    private static readonly Uri Page = new("https://www.dubizzle.com.eg/en/vehicles/cars-for-sale/");

    [Theory]
    [InlineData(503, "Security check | Dubizzle", null)]
    [InlineData(403, "Forbidden", null)]
    [InlineData(429, null, null)]
    [InlineData(200, "Just a moment...", null)]
    [InlineData(200, "Attention Required! | Cloudflare", null)]
    [InlineData(200, "Cars for sale", "<div class=\"g-recaptcha\" data-sitekey=\"x\"></div>")]
    public void Bot_checks_are_recognised(int status, string? title, string? html)
    {
        BlockDetector.Describe(Page, status, title, html).ShouldNotBeNull().ShouldContain("not bypassed");
    }

    [Theory]
    [InlineData(200, "Used cars for sale in Egypt | Dubizzle", "<html><body>cars</body></html>")]
    [InlineData(200, "Cars", "<script type=\"application/ld+json\">{}</script> <script src=\"/recaptcha-provider.js\"></script> g-recaptcha")]
    public void Real_pages_are_not_mistaken_for_blocks(int status, string title, string html)
    {
        BlockDetector.Describe(Page, status, title, html).ShouldBeNull();
    }

    [Theory]
    [InlineData("https://schema.org/AutomaticTransmission", "Automatic")]
    [InlineData("https://schema.org/ManualTransmission", "Manual")]
    [InlineData("https://schema.org/Gasoline", "Gasoline")]
    [InlineData("أوتوماتيك", "أوتوماتيك")]
    public void Schema_org_enum_urls_become_plain_words(string value, string expected)
    {
        SchemaOrgCar.SchemaValue(value).ShouldBe(expected);
    }
}
