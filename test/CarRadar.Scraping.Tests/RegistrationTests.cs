using System;
using System.Linq;
using CarRadar.Scraping;
using CarRadar.Scraping.Http;
using CarRadar.Scraping.Scheduling;
using CarRadar.Sources;
using Shouldly;
using Volo.Abp.DependencyInjection;
using Xunit;

namespace CarRadar;

/// <summary>
/// The runner and the scheduler resolve these by interface. ABP's conventional registration only exposes
/// interfaces named after the class, so check with ABP's own rules that each one is reachable.
/// </summary>
public class RegistrationTests
{
    [Theory]
    [InlineData(typeof(CarRadar.Scraping.Adapters.Biddex.BiddexAdapter), typeof(IListingSourceAdapter))]
    [InlineData(typeof(PoliteHttpClient), typeof(IPoliteHttpClient))]
    [InlineData(typeof(HangfireSourceScheduler), typeof(ISourceScheduler))]
    public void Is_registered_under_its_interface(Type implementation, Type service)
    {
        ExposedServiceExplorer.GetExposedServices(implementation).ShouldContain(service);
    }

    [Fact]
    public void Every_adapter_is_registered_as_an_adapter()
    {
        var adapters = typeof(PoliteHttpClient).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IListingSourceAdapter).IsAssignableFrom(t))
            .ToList();

        adapters.ShouldNotBeEmpty();
        adapters.ShouldAllBe(t => ExposedServiceExplorer.GetExposedServices(t).Contains(typeof(IListingSourceAdapter)));
    }
}
