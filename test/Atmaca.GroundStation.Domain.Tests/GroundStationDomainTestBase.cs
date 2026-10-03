using Volo.Abp.Modularity;

namespace Atmaca.GroundStation;

/* Inherit from this class for your domain layer tests. */
public abstract class GroundStationDomainTestBase<TStartupModule> : GroundStationTestBase<TStartupModule>
    where TStartupModule : IAbpModule
{

}
