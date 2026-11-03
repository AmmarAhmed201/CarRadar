using System;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using CarRadar.Scraping.Http;
using CarRadar.Sources;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Volo.Abp;
using Volo.Abp.BackgroundJobs.Hangfire;
using Volo.Abp.Modularity;

namespace CarRadar;

/// <summary>Source adapters, the polite HTTP client and the Hangfire schedule. Only the API host loads it.</summary>
[DependsOn(
    typeof(CarRadarDomainModule),
    typeof(AbpBackgroundJobsHangfireModule)
)]
public class CarRadarScrapingModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        var configuration = context.Services.GetConfiguration();
        Configure<ScrapingHttpOptions>(configuration.GetSection(ScrapingHttpOptions.SectionName));

        context.Services.TryAddSingleton(TimeProvider.System);

        context.Services
            .AddHttpClient(ScrapingHttpOptions.HttpClientName)
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                AutomaticDecompression = DecompressionMethods.All,
                // No cookies: every request is an anonymous visit, we never hold a session.
                UseCookies = false,
                AllowAutoRedirect = true,
                MaxAutomaticRedirections = 5,
                PooledConnectionLifetime = TimeSpan.FromMinutes(10)
            })
            .ConfigureHttpClient((services, client) =>
            {
                var options = services.GetRequiredService<IOptions<ScrapingHttpOptions>>().Value;
                // PoliteHttpClient applies its own per-request timeout; this is only a backstop.
                client.Timeout = options.Timeout + TimeSpan.FromSeconds(10);
                client.MaxResponseContentBufferSize = options.MaxResponseBytes;
            });
    }

    public override async Task OnApplicationInitializationAsync(ApplicationInitializationContext context)
    {
        try
        {
            await context.ServiceProvider.GetRequiredService<ISourceScheduler>().SyncAllAsync();
        }
        catch (Exception ex)
        {
            // A missing database at start-up must not stop the API; the schedule is synced again on every edit.
            context.ServiceProvider.GetRequiredService<ILogger<CarRadarScrapingModule>>()
                .LogError(ex, "Could not schedule the scraping jobs at start-up");
        }
    }
}
