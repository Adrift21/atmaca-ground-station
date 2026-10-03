using Volo.Abp.Modularity;

namespace Atmaca.GroundStation;

[DependsOn(
    typeof(GroundStationApplicationModule),
    typeof(GroundStationDomainTestModule)
)]
public class GroundStationApplicationTestModule : AbpModule
{

}
