using Volo.Abp.Modularity;

namespace Atmaca.GroundStation;

[DependsOn(
    typeof(GroundStationDomainModule),
    typeof(GroundStationTestBaseModule)
)]
public class GroundStationDomainTestModule : AbpModule
{

}
