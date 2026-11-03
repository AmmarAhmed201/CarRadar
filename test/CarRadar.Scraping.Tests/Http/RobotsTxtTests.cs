using System;
using CarRadar.Scraping;
using CarRadar.Scraping.Http;
using Shouldly;
using Xunit;

namespace CarRadar.Http;

public class RobotsTxtTests
{
    // An excerpt of https://www.biddex.com/robots.txt as of 2026-11-03.
    private const string Biddex = """
        User-Agent: *
        Disallow: /notifications
        Disallow: /ar/order-now
        Disallow: /ar/product/*/pay/*
        Disallow: /ar/product/*/overview/*
        Disallow: /ar/auction/*
        Disallow: /ar/me/*

        Sitemap: https://biddex.com/sitemap.xml
        """;

    [Theory]
    [InlineData("/ar/cars/used", true)]
    [InlineData("/ar/cars/used?page=12", true)]
    [InlineData("/ar/product/bmw-bmw-318i-exclusive-5-2017-black-gasoline-13096/details", true)]
    [InlineData("/ar/product/bmw-13096/pay/1", false)]
    [InlineData("/ar/product/bmw-13096/overview/1", false)]
    [InlineData("/ar/auction/55", false)]
    [InlineData("/ar/me/favorites", false)]
    [InlineData("/notifications", false)]
    public void Biddex_rules(string path, bool allowed)
    {
        RobotsTxt.Parse(Biddex, "CarRadarBot").IsAllowed(new Uri("https://www.biddex.com" + path)).ShouldBe(allowed);
    }

    [Fact]
    public void A_group_naming_our_bot_replaces_the_star_group()
    {
        var robots = RobotsTxt.Parse("""
            User-agent: *
            Disallow: /

            User-agent: CarRadarBot
            Disallow: /private
            Crawl-delay: 10
            """, "CarRadarBot");

        robots.IsAllowed(new Uri("https://x.test/cars")).ShouldBeTrue();
        robots.IsAllowed(new Uri("https://x.test/private/1")).ShouldBeFalse();
        robots.CrawlDelay.ShouldBe(TimeSpan.FromSeconds(10));
    }

    [Fact]
    public void Other_bots_groups_do_not_apply_to_us()
    {
        var robots = RobotsTxt.Parse("""
            User-agent: Googlebot
            Disallow:

            User-agent: *
            Disallow: /
            """, "CarRadarBot");

        robots.IsAllowed(new Uri("https://x.test/cars")).ShouldBeFalse();
    }

    [Fact]
    public void Longest_rule_wins_and_allow_wins_a_tie()
    {
        var robots = RobotsTxt.Parse("""
            User-agent: *
            Disallow: /cars
            Allow: /cars/used
            Disallow: /cars/used/old
            Allow: /x
            Disallow: /x
            """, "CarRadarBot");

        robots.IsAllowed(new Uri("https://x.test/cars/new")).ShouldBeFalse();
        robots.IsAllowed(new Uri("https://x.test/cars/used/1")).ShouldBeTrue();
        robots.IsAllowed(new Uri("https://x.test/cars/used/old/1")).ShouldBeFalse();
        robots.IsAllowed(new Uri("https://x.test/x")).ShouldBeTrue();
    }

    [Fact]
    public void Dollar_anchors_the_end()
    {
        var robots = RobotsTxt.Parse("""
            User-agent: *
            Disallow: /*.pdf$
            """, "CarRadarBot");

        robots.IsAllowed(new Uri("https://x.test/a.pdf")).ShouldBeFalse();
        robots.IsAllowed(new Uri("https://x.test/a.pdf?download=1")).ShouldBeTrue();
    }

    [Theory]
    [InlineData(403, true)]
    [InlineData(401, true)]
    [InlineData(503, true)]
    [InlineData(404, false)]
    [InlineData(410, false)]
    public void A_refused_robots_txt_keeps_us_out_but_a_missing_one_does_not(int status, bool keepOut)
    {
        var robots = RobotsTxt.FromResponse("x.test", status, null, "CarRadarBot");

        if (keepOut)
        {
            Should.Throw<SourceBlockedException>(() => robots.EnsureAllowed(new Uri("https://x.test/cars")))
                .Message.ShouldContain($"HTTP {status}");
        }
        else
        {
            Should.NotThrow(() => robots.EnsureAllowed(new Uri("https://x.test/cars")));
        }
    }

    [Fact]
    public void Empty_disallow_and_empty_file_allow_everything()
    {
        RobotsTxt.Parse("User-agent: *\nDisallow:\n", "CarRadarBot").IsAllowed(new Uri("https://x.test/a")).ShouldBeTrue();
        RobotsTxt.Parse("", "CarRadarBot").IsAllowed(new Uri("https://x.test/a")).ShouldBeTrue();
    }
}
