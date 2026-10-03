using System.Threading.Tasks;

namespace Atmaca.GroundStation.Data;

public interface IGroundStationDbSchemaMigrator
{
    Task MigrateAsync();
}
