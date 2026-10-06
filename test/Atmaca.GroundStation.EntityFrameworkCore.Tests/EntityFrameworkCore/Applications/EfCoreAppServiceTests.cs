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

[Collection(GroundStationTestConsts.CollectionDefinitionName)]
public class EfCoreFlightLogAppServiceTests : Atmaca.GroundStation.Flights.FlightLogAppServiceTests<GroundStationEntityFrameworkCoreTestModule>
{
}

[Collection(GroundStationTestConsts.CollectionDefinitionName)]
public class EfCoreFlightAnalysisAppServiceTests : Atmaca.GroundStation.Flights.FlightAnalysisAppServiceTests<GroundStationEntityFrameworkCoreTestModule>
{
}

[Collection(GroundStationTestConsts.CollectionDefinitionName)]
public class EfCoreParameterSetAppServiceTests : Atmaca.GroundStation.ParameterSets.ParameterSetAppServiceTests<GroundStationEntityFrameworkCoreTestModule>
{
}

[Collection(GroundStationTestConsts.CollectionDefinitionName)]
public class EfCoreTestSessionAppServiceTests : Atmaca.GroundStation.TestSessions.TestSessionAppServiceTests<GroundStationEntityFrameworkCoreTestModule>
{
}

[Collection(GroundStationTestConsts.CollectionDefinitionName)]
public class EfCorePasswordResetByEmailTests : PasswordResetByEmailTests<GroundStationEntityFrameworkCoreTestModule>
{
}
