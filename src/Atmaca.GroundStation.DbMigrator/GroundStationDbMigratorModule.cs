using Atmaca.GroundStation.EntityFrameworkCore;
using Volo.Abp.Autofac;
using Volo.Abp.Modularity;

namespace Atmaca.GroundStation.DbMigrator;

[DependsOn(
    typeof(AbpAutofacModule),
    typeof(GroundStationEntityFrameworkCoreModule),
    typeof(GroundStationApplicationContractsModule)
)]
public class GroundStationDbMigratorModule : AbpModule
{
}
