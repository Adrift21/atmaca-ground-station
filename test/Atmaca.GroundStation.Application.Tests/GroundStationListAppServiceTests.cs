using System;
using System.Linq;
using System.Threading.Tasks;
using Atmaca.GroundStation.Dashboard;
using Atmaca.GroundStation.Flights;
using Atmaca.GroundStation.ParameterSets;
using Atmaca.GroundStation.Pilots;
using Atmaca.GroundStation.TestSessions;
using Shouldly;
using Volo.Abp.Modularity;
using Xunit;

namespace Atmaca.GroundStation;

/// <summary>
/// The list services against the demo data of the mock-ups (seeded by GroundStationDemoDataSeeder).
/// </summary>
public abstract class GroundStationListAppServiceTests<TStartupModule> : GroundStationApplicationTestBase<TStartupModule>
    where TStartupModule : IAbpModule
{
    private readonly IFlightAppService _flightAppService;
    private readonly ITestSessionAppService _testSessionAppService;
    private readonly ISafetyParameterSetAppService _parameterSetAppService;
    private readonly IPilotAppService _pilotAppService;
    private readonly IDashboardAppService _dashboardAppService;

    protected GroundStationListAppServiceTests()
    {
        _flightAppService = GetRequiredService<IFlightAppService>();
        _testSessionAppService = GetRequiredService<ITestSessionAppService>();
        _parameterSetAppService = GetRequiredService<ISafetyParameterSetAppService>();
        _pilotAppService = GetRequiredService<IPilotAppService>();
        _dashboardAppService = GetRequiredService<IDashboardAppService>();
    }

    [Fact]
    public async Task Flights_Are_Listed_Newest_First_With_Names()
    {
        var result = await _flightAppService.GetListAsync(new GetFlightListInput());

        result.TotalCount.ShouldBe(8);
        result.Items.Select(f => f.Number).ShouldBe([23, 22, 21, 20, 19, 18, 17, 16]);

        var f23 = result.Items[0];
        f23.PilotName.ShouldBe("elif");
        f23.PilotType.ShouldBe(PilotType.Guest);
        f23.BatteryLabel.ShouldBe("B1");
        f23.Duration.ShouldBe(TimeSpan.FromSeconds(7 * 60 + 5));
        f23.MaxDistance.ShouldBe(51);
        f23.TestSessionName.ShouldBe("Guest flights");
        f23.ParameterSetName.ShouldBe("Guest – Park");
        f23.ParameterSetVersion.ShouldBe(2);
        f23.OverallResult.ShouldBe(FlightResult.Pass);
    }

    [Fact]
    public async Task Flights_Can_Be_Filtered_And_Paged()
    {
        var options = await _flightAppService.GetFilterOptionsAsync();
        var posHold = options.TestSessions.Single(s => s.Name == "PosHold tuning #2");
        var elif = options.Pilots.Single(p => p.Name == "elif");

        (await _flightAppService.GetListAsync(new GetFlightListInput { TestSessionId = posHold.Id }))
            .Items.Select(f => f.Number).ShouldBe([22, 21]);
        (await _flightAppService.GetListAsync(new GetFlightListInput { PilotId = elif.Id }))
            .Items.Select(f => f.Number).ShouldBe([23]);
        (await _flightAppService.GetListAsync(new GetFlightListInput { Result = FlightResult.Fail }))
            .Items.Select(f => f.Number).ShouldBe([21]);

        var page = await _flightAppService.GetListAsync(new GetFlightListInput { SkipCount = 2, MaxResultCount = 3 });
        page.TotalCount.ShouldBe(8);
        page.Items.Select(f => f.Number).ShouldBe([21, 20, 19]);
    }

    [Fact]
    public async Task Sessions_Are_Listed_Newest_First_With_Flight_Count()
    {
        var sessions = (await _testSessionAppService.GetListAsync()).Items;

        sessions.Count.ShouldBe(7);
        sessions[0].Name.ShouldBe("Battery RTH #2");
        sessions[0].Status.ShouldBe(TestSessionStatus.Planned);
        sessions.Single(s => s.Name == "PosHold tuning #2").FlightCount.ShouldBe(2);
        sessions.Single(s => s.Name == "Weather check").Status.ShouldBe(TestSessionStatus.Cancelled);
    }

    [Fact]
    public async Task Parameter_Sets_Show_The_Latest_Version_Only()
    {
        var sets = (await _parameterSetAppService.GetListAsync()).Items;

        sets.Select(s => s.Name).ShouldBe(["Owner – Field", "Guest – Park", "Guest – Picnic"]);
        sets.Select(s => s.Version).ShouldBe([4, 2, 1]);

        var park = sets[1];
        park.RadiusR.ShouldBe(50);
        park.AltitudeH.ShouldBe(30);
        park.AssignedPilots.ShouldBe(["ali", "elif", "umut", "Pilot #5"]);
        sets[2].AssignedPilots.ShouldBeEmpty();
    }

    [Fact]
    public async Task Pilots_Show_Profile_Set_And_Erased_State()
    {
        var pilots = (await _pilotAppService.GetListAsync(new GetPilotListInput())).Items;

        pilots.Select(p => p.Name).ShouldBe(["kaan", "ali", "elif", "umut", "Pilot #5"]);

        var kaan = pilots[0];
        kaan.ProfileName.ShouldBe(PilotProfileConsts.OwnerProfileName);
        kaan.ParameterSetName.ShouldBe("Owner – Field");
        kaan.ParameterSetVersion.ShouldBe(4);

        pilots.Single(p => p.Name == "umut").ShgmRegistered.ShouldBeFalse();

        var erased = pilots.Last();
        erased.IsErased.ShouldBeTrue();
        erased.DataConsent.ShouldBeFalse();
    }

    [Fact]
    public async Task Dashboard_Summarises_The_Demo_Data()
    {
        var dashboard = await _dashboardAppService.GetAsync(includeSynthetic: true);

        dashboard.FlightsAnalysed.ShouldBe(8);
        dashboard.TotalFlightTime.ShouldBe(TimeSpan.FromSeconds(250 + 344 + 602 + 390 + 588 + 492 + 492 + 425));
        dashboard.CompletedSessionCount.ShouldBe(5);
        dashboard.RecentFlights.Select(f => f.Number).ShouldBe([23, 22, 21, 20]);
    }
}
