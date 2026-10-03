using Xunit;

namespace Atmaca.GroundStation.EntityFrameworkCore.Applications;

[Collection(GroundStationTestConsts.CollectionDefinitionName)]
public class EfCoreGroundStationListAppServiceTests : GroundStationListAppServiceTests<GroundStationEntityFrameworkCoreTestModule>
{
}
