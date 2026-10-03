using Atmaca.GroundStation.Pilots;
using Atmaca.GroundStation.Users;
using Xunit;

namespace Atmaca.GroundStation.EntityFrameworkCore.Applications;

[Collection(GroundStationTestConsts.CollectionDefinitionName)]
public class EfCoreUserAccountAppServiceTests : UserAccountAppServiceTests<GroundStationEntityFrameworkCoreTestModule>
{
}

[Collection(GroundStationTestConsts.CollectionDefinitionName)]
public class EfCorePilotAppServiceTests : PilotAppServiceTests<GroundStationEntityFrameworkCoreTestModule>
{
}
