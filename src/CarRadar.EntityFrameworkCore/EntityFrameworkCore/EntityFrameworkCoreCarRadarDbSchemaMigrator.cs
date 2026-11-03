using System;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using CarRadar.Data;
using Volo.Abp.DependencyInjection;

namespace CarRadar.EntityFrameworkCore;

public class EntityFrameworkCoreCarRadarDbSchemaMigrator
    : ICarRadarDbSchemaMigrator, ITransientDependency
{
    private readonly IServiceProvider _serviceProvider;

    public EntityFrameworkCoreCarRadarDbSchemaMigrator(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
    }

    public async Task MigrateAsync()
    {
        /* We intentionally resolving the CarRadarDbContext
         * from IServiceProvider (instead of directly injecting it)
         * to properly get the connection string of the current tenant in the
         * current scope.
         */

        await _serviceProvider
            .GetRequiredService<CarRadarDbContext>()
            .Database
            .MigrateAsync();
    }
}
