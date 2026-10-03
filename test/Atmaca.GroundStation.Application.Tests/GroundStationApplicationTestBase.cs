using Volo.Abp.Modularity;

namespace Atmaca.GroundStation;

public abstract class GroundStationApplicationTestBase<TStartupModule> : GroundStationTestBase<TStartupModule>
    where TStartupModule : IAbpModule
{

}
