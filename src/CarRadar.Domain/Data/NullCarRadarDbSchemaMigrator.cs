using System.Threading.Tasks;
using Volo.Abp.DependencyInjection;

namespace CarRadar.Data;

/* This is used if database provider does't define
 * ICarRadarDbSchemaMigrator implementation.
 */
public class NullCarRadarDbSchemaMigrator : ICarRadarDbSchemaMigrator, ITransientDependency
{
    public Task MigrateAsync()
    {
        return Task.CompletedTask;
    }
}
