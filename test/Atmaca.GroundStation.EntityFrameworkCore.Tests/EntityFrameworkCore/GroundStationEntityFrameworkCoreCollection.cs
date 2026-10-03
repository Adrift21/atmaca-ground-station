using Xunit;

namespace Atmaca.GroundStation.EntityFrameworkCore;

[CollectionDefinition(GroundStationTestConsts.CollectionDefinitionName)]
public class GroundStationEntityFrameworkCoreCollection : ICollectionFixture<GroundStationEntityFrameworkCoreFixture>
{

}
