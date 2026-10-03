using Atmaca.GroundStation.Samples;
using Xunit;

namespace Atmaca.GroundStation.EntityFrameworkCore.Domains;

[Collection(GroundStationTestConsts.CollectionDefinitionName)]
public class EfCoreSampleDomainTests : SampleDomainTests<GroundStationEntityFrameworkCoreTestModule>
{

}
