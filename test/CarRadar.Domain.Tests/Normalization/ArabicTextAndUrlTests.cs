using Shouldly;
using Xunit;

namespace CarRadar.Normalization;

public class ArabicTextAndUrlTests
{
    [Theory]
    [InlineData("مدينة ٦ أكتوبر", "مدينه 6 اكتوبر")]
    [InlineData("الإسكندرية", "الاسكندريه")]
    [InlineData("مُحَمَّد", "محمد")]
    [InlineData("القاهـــرة", "القاهره")]
    [InlineData("6th of October", "6 of october")]
    [InlineData("  Sheikh-Zayed,  Giza ", "sheikh zayed giza")]
    [InlineData("الشيخ زايد، الجيزة", "الشيخ زايد الجيزه")]
    [InlineData(null, "")]
    public void Fold_normalizes_spelling_variants(string? input, string expected)
    {
        ArabicText.Fold(input).ShouldBe(expected);
    }

    [Fact]
    public void ToLatinDigits_converts_arabic_and_persian_digits_and_separators()
    {
        ArabicText.ToLatinDigits("٤٥٠٬٠٠٠ و ۱۲۳ و ١٫٥").ShouldBe("450,000 و 123 و 1.5");
    }

    [Theory]
    [InlineData("https://www.dubizzle.com.eg/ad/elantra-ID123.html?utm_source=fb&utm_medium=x#gallery", "https://dubizzle.com.eg/ad/elantra-ID123.html")]
    [InlineData("http://dubizzle.com.eg/ad/elantra-ID123.html/", "https://dubizzle.com.eg/ad/elantra-ID123.html")]
    [InlineData("https://m.facebook.com/marketplace/item/123456/?ref=search&mibextid=abc", "https://facebook.com/marketplace/item/123456")]
    [InlineData("https://www.facebook.com/groups/111/permalink/222/?__cft__[0]=xyz&__tn__=R", "https://facebook.com/groups/111/permalink/222")]
    [InlineData("https://web.facebook.com/permalink.php?story_fbid=5&id=7&ref=x", "https://facebook.com/permalink.php?id=7&story_fbid=5")]
    [InlineData("https://www.carsemsar.com/en/listing/42?page=2", "https://carsemsar.com/en/listing/42?page=2")]
    public void Normalize_removes_tracking_and_host_variants(string url, string expected)
    {
        UrlNormalizer.Normalize(url).ShouldBe(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not a url")]
    [InlineData("/ar/cars/123")]
    [InlineData("ftp://example.com/file")]
    [InlineData("javascript:alert(1)")]
    public void Normalize_rejects_non_http_urls(string? url)
    {
        UrlNormalizer.Normalize(url).ShouldBeNull();
    }

    [Fact]
    public void Hash_is_stable_sha256_hex()
    {
        var hash = UrlNormalizer.Hash("https://facebook.com/marketplace/item/123456");
        hash.Length.ShouldBe(64);
        hash.ShouldBe(UrlNormalizer.Hash(UrlNormalizer.Normalize("https://www.facebook.com/marketplace/item/123456/?ref=x")!));
    }
}
