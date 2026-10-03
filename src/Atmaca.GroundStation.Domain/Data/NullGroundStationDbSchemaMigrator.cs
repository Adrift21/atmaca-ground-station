using System.Threading.Tasks;
using Volo.Abp.DependencyInjection;

namespace Atmaca.GroundStation.Data;

/* This is used if database provider does't define
 * IGroundStationDbSchemaMigrator implementation.
 */
public class NullGroundStationDbSchemaMigrator : IGroundStationDbSchemaMigrator, ITransientDependency
{
    public Task MigrateAsync()
    {
        return Task.CompletedTask;
    }
}
