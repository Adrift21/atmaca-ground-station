using Atmaca.GroundStation.Samples;
using Xunit;

namespace Atmaca.GroundStation.EntityFrameworkCore.Applications;

[Collection(GroundStationTestConsts.CollectionDefinitionName)]
public class EfCoreSampleAppServiceTests : SampleAppServiceTests<GroundStationEntityFrameworkCoreTestModule>
{

}
