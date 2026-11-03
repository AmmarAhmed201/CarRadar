using System.Threading.Tasks;

namespace CarRadar.Data;

public interface ICarRadarDbSchemaMigrator
{
    Task MigrateAsync();
}
