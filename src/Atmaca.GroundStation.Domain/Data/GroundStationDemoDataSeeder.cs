using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Atmaca.GroundStation.Fleet;
using Atmaca.GroundStation.Flights;
using Atmaca.GroundStation.Identity;
using Atmaca.GroundStation.Metrics;
using Atmaca.GroundStation.ParameterSets;
using Atmaca.GroundStation.ParameterSets.Scripts;
using Atmaca.GroundStation.Pilots;
using Atmaca.GroundStation.SuccessCriteria;
using Atmaca.GroundStation.TestSessions;
using Volo.Abp;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Guids;
using Volo.Abp.Identity;
using static Microsoft.AspNetCore.Identity.AbpIdentityResultExtensions;

namespace Atmaca.GroundStation.Data;

/// <summary>
/// Illustrative data of the mock-ups (mockups/mockups.html) and the RAD scenarios SCN-01, SCN-03 and SCN-07:
/// the user accounts of the "Users" mock-up, pilots kaan/elif/umut/ali, the sets Owner – Field, Guest – Park and
/// Guest – Picnic, the test sessions of November 2026 and flights #16–#23 with their summary values, events and
/// metrics. The demo logs have no original file in BLOB storage and no telemetry samples.
/// Users are added one by one if missing; the rest runs only once (skipped when any set exists).
/// </summary>
public class GroundStationDemoDataSeeder : ITransientDependency
{
    /// <summary>INAV version of the air vehicle (decided in October 2026: the stable 9.1.0).</summary>
    private const string DemoFirmwareVersion = "9.1.0";

    private static readonly HomePoint NorthField = new(41.17000, 29.60000, 0);
    private static readonly HomePoint CityPark = new(41.17104, 29.60282, 0);

    private readonly IRepository<Pilot, Guid> _pilotRepository;
    private readonly IRepository<Drone, Guid> _droneRepository;
    private readonly IRepository<Battery, Guid> _batteryRepository;
    private readonly IRepository<SafetyParameterSet, Guid> _parameterSetRepository;
    private readonly IRepository<TestSession, Guid> _testSessionRepository;
    private readonly IRepository<FlightLog, Guid> _flightLogRepository;
    private readonly IRepository<ConfigurationScript, Guid> _scriptRepository;
    private readonly ConfigurationScriptGenerator _scriptGenerator;
    private readonly IdentityUserManager _userManager;
    private readonly IGuidGenerator _guidGenerator;

    public GroundStationDemoDataSeeder(
        IRepository<Pilot, Guid> pilotRepository,
        IRepository<Drone, Guid> droneRepository,
        IRepository<Battery, Guid> batteryRepository,
        IRepository<SafetyParameterSet, Guid> parameterSetRepository,
        IRepository<TestSession, Guid> testSessionRepository,
        IRepository<FlightLog, Guid> flightLogRepository,
        IRepository<ConfigurationScript, Guid> scriptRepository,
        ConfigurationScriptGenerator scriptGenerator,
        IdentityUserManager userManager,
        IGuidGenerator guidGenerator)
    {
        _pilotRepository = pilotRepository;
        _droneRepository = droneRepository;
        _batteryRepository = batteryRepository;
        _parameterSetRepository = parameterSetRepository;
        _testSessionRepository = testSessionRepository;
        _flightLogRepository = flightLogRepository;
        _scriptRepository = scriptRepository;
        _scriptGenerator = scriptGenerator;
        _userManager = userManager;
        _guidGenerator = guidGenerator;
    }

    public async Task SeedAsync(PilotProfile ownerProfile, PilotProfile guestProfile, string initialPassword)
    {
        /* User accounts (mock-up "Users"); the initial password must be changed at the first login */

        await CreateUserIfMissingAsync("kaan", "Kaan Emre", "Evci", GroundStationRoles.Administrator, initialPassword);
        await CreateUserIfMissingAsync("umut", "Umut Can", "Ünlü", GroundStationRoles.Administrator, initialPassword);
        await CreateUserIfMissingAsync("ali", "Ali Yağmur", "Demirel", GroundStationRoles.Analyst, initialPassword);
        await CreateUserIfMissingAsync("supervisor", "Supervisor", null, GroundStationRoles.Analyst, initialPassword);
        await CreateUserIfMissingAsync("test", "Old test account", null, GroundStationRoles.Analyst, initialPassword,
            isActive: false);

        if (await _parameterSetRepository.GetCountAsync() > 0)
        {
            return;
        }

        /* Fleet (RAD Table 3) */

        var drone = new Drone(_guidGenerator.Create(), "ATMACA-1", "GEPRC GEP-Vapor-D6, 6-inch", 980, DemoFirmwareVersion);
        var b1 = new Battery(_guidGenerator.Create(), "B1", 6, 3000, cycleCount: 18);
        var b2 = new Battery(_guidGenerator.Create(), "B2", 6, 3000, cycleCount: 15);
        await _droneRepository.InsertAsync(drone);
        await _batteryRepository.InsertManyAsync([b1, b2]);

        /* Safety parameter sets (SCN-01, SCN-03, SCN-07) */

        var ownerFence = new FenceRule(radiusR: 300, altitudeH: 120, releaseMarginM: 20, confirmTime: 1.0);

        var ownerV1 = new SafetyParameterSet(_guidGenerator.Create(), "Owner – Field", PilotType.Owner,
            ownerFence, Battery(returnCostK: 1.00), OwnerReturn(rthAltitude: 25));
        var ownerV2 = ownerV1.CreateNextVersion(_guidGenerator.Create(),
            ownerFence, Battery(returnCostK: 1.00), OwnerReturn(rthAltitude: 30));
        var ownerV3 = ownerV2.CreateNextVersion(_guidGenerator.Create(),
            ownerFence, Battery(returnCostK: 0.95), OwnerReturn(rthAltitude: 30));
        var ownerV4 = ownerV3.CreateNextVersion(_guidGenerator.Create(),
            ownerFence, Battery(returnCostK: 0.90), OwnerReturn(rthAltitude: 30));

        var parkV1 = new SafetyParameterSet(_guidGenerator.Create(), "Guest – Park", PilotType.Guest,
            new FenceRule(40, 30, 15, 1.0), Battery(returnCostK: 0.90), GuestReturn(20, fenceReturnAltitude: 12, easyMaxSpeed: 5));
        var parkV2 = parkV1.CreateNextVersion(_guidGenerator.Create(),
            new FenceRule(50, 30, 15, 1.0), Battery(returnCostK: 0.90), GuestReturn(20, fenceReturnAltitude: 12, easyMaxSpeed: 5));

        // SCN-07: copied from Guest – Park v2, R 40 / H 20 / m 10, k suggested 0.88, fence-return altitude fixed to 8 m.
        var picnicV1 = new SafetyParameterSet(_guidGenerator.Create(), "Guest – Picnic", PilotType.Guest,
            new FenceRule(40, 20, 10, 1.0), Battery(returnCostK: 0.88), GuestReturn(15, fenceReturnAltitude: 8, easyMaxSpeed: 4));

        SetCreationTime(ownerV1, Tr(2026, 11, 1, 20, 0));
        SetCreationTime(ownerV2, Tr(2026, 11, 5, 21, 30));
        SetCreationTime(ownerV3, Tr(2026, 11, 8, 19, 0));
        SetCreationTime(ownerV4, Tr(2026, 11, 22, 9, 30));
        SetCreationTime(parkV1, Tr(2026, 11, 20, 20, 0));
        SetCreationTime(parkV2, Tr(2026, 11, 26, 19, 45));
        SetCreationTime(picnicV1, Tr(2026, 11, 28, 21, 10));

        await _parameterSetRepository.InsertManyAsync([ownerV1, ownerV2, ownerV3, ownerV4, parkV1, parkV2, picnicV1]);

        // Scripts loaded on ATMACA-1 before the flights below, which are analysed with them (RAD P3). Guest – Picnic v1
        // has none yet, so its page warns that it is not on the drone.
        await _scriptRepository.InsertManyAsync([
            DemoScript(ownerV3, drone, Tr(2026, 11, 8, 19, 30)),
            DemoScript(ownerV4, drone, Tr(2026, 11, 22, 10, 0)),
            DemoScript(parkV2, drone, Tr(2026, 11, 28, 13, 30))
        ]);

        /* Pilots (mock-up "Pilots") */

        var kaan = new Pilot(_guidGenerator.Create(), 1, "kaan", PilotType.Owner)
            .AssignProfile(ownerProfile.Id).AssignParameterSet(ownerV4.Id)
            .SetShgmRegistration(true, Tr(2026, 10, 15)).SetDataConsent(true, Tr(2026, 10, 15));
        var elif = new Pilot(_guidGenerator.Create(), 2, "elif", PilotType.Guest)
            .AssignProfile(guestProfile.Id).AssignParameterSet(parkV2.Id)
            .SetShgmRegistration(true, Tr(2026, 11, 20)).SetDataConsent(true, Tr(2026, 11, 20));
        var umut = new Pilot(_guidGenerator.Create(), 3, "umut", PilotType.Guest)
            .AssignProfile(guestProfile.Id).AssignParameterSet(parkV2.Id)
            .SetShgmRegistration(false, null).SetDataConsent(true, Tr(2026, 11, 12));
        var ali = new Pilot(_guidGenerator.Create(), 4, "ali", PilotType.Guest)
            .AssignProfile(guestProfile.Id).AssignParameterSet(parkV2.Id)
            .SetShgmRegistration(true, Tr(2026, 11, 12)).SetDataConsent(true, Tr(2026, 11, 12));
        var erased = new Pilot(_guidGenerator.Create(), 5, "erased", PilotType.Guest)
            .AssignProfile(guestProfile.Id).AssignParameterSet(parkV2.Id);
        erased.Erase();

        await _pilotRepository.InsertManyAsync([kaan, elif, umut, ali, erased]);

        /* Test sessions (mock-up "Test Sessions"); stored after the flights, whose ids the objectives refer to */

        var firstHover = Session("First hover", Tr(2026, 11, 10, 15, 30), Tr(2026, 11, 10, 16, 30), "North field",
                4, 7, 14, (12, 12),
            (null, "First hover in Easy mode, at least 30 s with centred sticks"));
        var weatherCheck = Session("Weather check", Tr(2026, 11, 13, 10, 0), null, "North field", 28, 41, 9, null,
            (SuccessCriteriaCatalog.PositionHold.Id, "Second hover for SC-2"));
        var failsafeTrials = Session("Failsafe trials", Tr(2026, 11, 15, 11, 15), Tr(2026, 11, 15, 12, 45), "North field",
                6, 10, 13, (12, 12),
                (SuccessCriteriaCatalog.FailsafeRth.Id, "RTH ≤ 2 s after the link loss"),
                (null, "Pilot regains control by moving the sticks when the link returns"));
        var batteryRth1 = Session("Battery RTH #1", Tr(2026, 11, 22, 14, 15), Tr(2026, 11, 22, 15, 45), "North field",
                7, 11, 9, (11, 12),
                (SuccessCriteriaCatalog.BatteryRth.Id, "Trigger within ±50 mAh of T(d), ≥ 20 % left"),
                (null, "Cross-check the remaining charge with the charger"));
        var posHold2 = Session("PosHold tuning #2", Tr(2026, 11, 28, 10, 15), Tr(2026, 11, 28, 11, 30), "North field",
                9, 14, 11, (12, 12),
                (SuccessCriteriaCatalog.PositionHold.Id, "Position hold drift ≤ 1.5 m RMS"),
                (null, "Repeat hover with original PID for reference"),
                (null, "Altitude hold ≤ 1 m RMS"))
            .SetNotes("Comparison #21 vs #22 saved: RMS drift −37 %. Gusts did not exceed the 15 km/h test limit, " +
                      "so the results are comparable with SC-2.");
        var guestFlights = Session("Guest flights", Tr(2026, 11, 28, 14, 0), Tr(2026, 11, 28, 15, 30), "City park meadow",
                8, 12, 12, (14, 14),
                (SuccessCriteriaCatalog.GuestGeofence.Id, "Fence return ≤ 1 s, overshoot ≤ 15 m, control returned"),
                (SuccessCriteriaCatalog.GuestProfileLock.Id, "Exhaustive switch test with the guest profile"));
        var batteryRth2 = Session("Battery RTH #2", Tr(2026, 12, 5, 10, 0), null, "North field", null, null, null, null,
                (SuccessCriteriaCatalog.BatteryRth.Id, "Second and third battery-return trial at 200 m and 350 m"));

        /* Flight logs and flights #16–#23 (mock-up "Flights") */

        var log4 = AnalysedLog(drone, "LOG00004.TXT", Tr(2026, 11, 10, 18, 0), 3_520_000);
        var f16 = NewFlight(log4, drone, 16, 1, Tr(2026, 11, 10, 16, 5), 4 * 60 + 10, 22, 8, 650, FlightResult.Pass, NorthField)
            .LinkPilot(kaan.Id).LinkBattery(b1.Id).LinkTestSession(firstHover.Id).UseParameterSet(ownerV3.Id);
        AddEvents(f16, (0, FlightEventType.Arm, null), (2, FlightEventType.ModeChange, "EASY"),
            (238, FlightEventType.Landing, "Landing button pressed"), (250, FlightEventType.Disarm, null));
        AddMetrics(f16, (MetricDefinitions.HoverDriftRms, 1.4), (MetricDefinitions.HoverDriftMax, 2.8),
            (MetricDefinitions.AltitudeHoldRms, 0.5), (MetricDefinitions.HoverSegmentDuration, 42),
            (MetricDefinitions.ChargeUsed, 650));

        var log5 = AnalysedLog(drone, "LOG00005.TXT", Tr(2026, 11, 15, 14, 0), 13_380_000);
        var f17 = NewFlight(log5, drone, 17, 1, Tr(2026, 11, 15, 11, 48), 5 * 60 + 44, 104, 25, 900, FlightResult.Pass, NorthField)
            .LinkPilot(kaan.Id).LinkBattery(b2.Id).LinkTestSession(failsafeTrials.Id).UseParameterSet(ownerV3.Id);
        AddEvents(f17, (0, FlightEventType.Arm, null), (3, FlightEventType.ModeChange, "NORMAL"),
            (120.6, FlightEventType.Failsafe, null), (120.6, FlightEventType.RthStart, "FAILSAFE"),
            (152, FlightEventType.ModeChange, "NORMAL"), (330, FlightEventType.Landing, null),
            (344, FlightEventType.Disarm, null));
        AddEventNorthOfHome(f17, 120.0, FlightEventType.LinkLost, 85);
        AddMetrics(f17, (MetricDefinitions.FailsafeResponse, 0.6), (MetricDefinitions.LandingError, 1.8),
            (MetricDefinitions.ReturnCost, 92.0 / 104), (MetricDefinitions.ReturnDistance, 104),
            (MetricDefinitions.ReturnCharge, 92), (MetricDefinitions.ChargeUsed, 900));

        var f18 = NewFlight(log5, drone, 18, 2, Tr(2026, 11, 15, 12, 20), 10 * 60 + 2, 262, 30, 1690, FlightResult.Pass, NorthField)
            .LinkPilot(kaan.Id).LinkBattery(b1.Id).LinkTestSession(failsafeTrials.Id).UseParameterSet(ownerV3.Id);
        AddEvents(f18, (0, FlightEventType.Arm, null), (3, FlightEventType.ModeChange, "NORMAL"),
            (210.5, FlightEventType.Failsafe, null), (210.5, FlightEventType.RthStart, "FAILSAFE"),
            (232, FlightEventType.ModeChange, "NORMAL"), (588, FlightEventType.Landing, null),
            (602, FlightEventType.Disarm, null));
        AddEventNorthOfHome(f18, 210.0, FlightEventType.LinkLost, 240);
        AddMetrics(f18, (MetricDefinitions.FailsafeResponse, 0.5), (MetricDefinitions.LandingError, 2.2),
            (MetricDefinitions.ReturnCost, 224.0 / 262), (MetricDefinitions.ReturnDistance, 262),
            (MetricDefinitions.ReturnCharge, 224), (MetricDefinitions.ChargeUsed, 1690));

        var log6 = AnalysedLog(drone, "LOG00006.TXT", Tr(2026, 11, 22, 17, 30), 13_610_000,
            framesLostPercent: 3.4, warning: "3.4 % of the frames could not be decoded.");
        var f19 = NewFlight(log6, drone, 19, 1, Tr(2026, 11, 22, 14, 41), 6 * 60 + 30, 180, 22, 1150, FlightResult.Crash, NorthField)
            .LinkPilot(kaan.Id).LinkBattery(b2.Id).LinkTestSession(batteryRth1.Id).UseParameterSet(ownerV4.Id)
            .SetNotes("Propeller strike after a hard landing; log incomplete.");
        AddEvents(f19, (0, FlightEventType.Arm, null), (3, FlightEventType.ModeChange, "NORMAL"),
            (390, FlightEventType.Disarm, "Impact"));
        AddMetrics(f19, (MetricDefinitions.ChargeUsed, 1150));

        var f20 = NewFlight(log6, drone, 20, 2, Tr(2026, 11, 22, 15, 12), 9 * 60 + 48, 322, 30, 2387, FlightResult.Warnings, NorthField)
            .LinkPilot(kaan.Id).LinkBattery(b1.Id).LinkTestSession(batteryRth1.Id).UseParameterSet(ownerV4.Id);
        AddEvents(f20, (0, FlightEventType.Arm, null), (3, FlightEventType.ModeChange, "NORMAL"),
            (493.0, FlightEventType.RthStart, "BATTERY"), (576, FlightEventType.Landing, null),
            (588, FlightEventType.Disarm, null));
        AddMetrics(f20, (MetricDefinitions.BatteryThresholdError, 13.1), (MetricDefinitions.RemainingCapacity, 20.4),
            (MetricDefinitions.LandingError, 2.0), (MetricDefinitions.ReturnCost, 298.0 / 322),
            (MetricDefinitions.ReturnDistance, 322), (MetricDefinitions.ReturnCharge, 298),
            (MetricDefinitions.ChargeUsed, 2387));

        var log8 = AnalysedLog(drone, "LOG00008.TXT", Tr(2026, 11, 28, 12, 0), 6_790_000);
        var f21 = NewFlight(log8, drone, 21, 1, Tr(2026, 11, 28, 10, 40), 8 * 60 + 12, 36, 10, 1310, FlightResult.Fail, NorthField)
            .LinkPilot(kaan.Id).LinkBattery(b2.Id).LinkTestSession(posHold2.Id).UseParameterSet(ownerV4.Id)
            .SetNotes("Before tuning");
        AddHoverEvents(f21, 492);
        AddMetrics(f21, (MetricDefinitions.HoverDriftRms, 1.9), (MetricDefinitions.HoverDriftMax, 3.6),
            (MetricDefinitions.AltitudeHoldRms, 0.6), (MetricDefinitions.HoverSegmentDuration, 58),
            (MetricDefinitions.ChargeUsed, 1310));

        var log9 = AnalysedLog(drone, "LOG00009.TXT", Tr(2026, 11, 28, 12, 5), 7_130_317);
        var f22 = NewFlight(log9, drone, 22, 1, Tr(2026, 11, 28, 11, 5), 8 * 60 + 12, 38, 10, 1290, FlightResult.Pass, NorthField)
            .LinkPilot(kaan.Id).LinkBattery(b2.Id).LinkTestSession(posHold2.Id).UseParameterSet(ownerV4.Id)
            .SetNotes("After PID tuning (P +10 %, D +5 %)");
        AddHoverEvents(f22, 492);
        AddMetrics(f22, (MetricDefinitions.HoverDriftRms, 1.2), (MetricDefinitions.HoverDriftMax, 2.4),
            (MetricDefinitions.AltitudeHoldRms, 0.4), (MetricDefinitions.HoverSegmentDuration, 61),
            (MetricDefinitions.ChargeUsed, 1290));

        // SCN-01: elif's first flight in the park with one fence breach and release.
        var log10 = AnalysedLog(drone, "LOG00010.TXT", Tr(2026, 11, 28, 16, 0), 5_910_000);
        var f23 = NewFlight(log10, drone, 23, 1, Tr(2026, 11, 28, 14, 32), 7 * 60 + 5, 51, 12, 1240, FlightResult.Pass, CityPark)
            .LinkPilot(elif.Id).LinkBattery(b1.Id).LinkTestSession(guestFlights.Id).UseParameterSet(parkV2.Id);
        AddEvents(f23, (0, FlightEventType.Arm, "Home recorded"), (4, FlightEventType.ModeChange, "EASY"),
            (211, FlightEventType.FenceBreach, "51 m"), (211.7, FlightEventType.RthStart, "FENCE"),
            (232, FlightEventType.FenceRelease, "35 m"), (232, FlightEventType.ModeChange, "EASY"),
            (401, FlightEventType.Landing, "Landing button pressed"), (425, FlightEventType.Disarm, "Touchdown"));
        AddMetrics(f23, (MetricDefinitions.HoverDriftRms, 1.2), (MetricDefinitions.HoverDriftMax, 2.4),
            (MetricDefinitions.AltitudeHoldRms, 0.4), (MetricDefinitions.FenceResponse, 0.7),
            (MetricDefinitions.FenceOvershootHorizontal, 9.8), (MetricDefinitions.FenceOvershootVertical, 1.0),
            (MetricDefinitions.LandingError, 1.1), (MetricDefinitions.RemainingCapacity, 58.7),
            (MetricDefinitions.ChargeUsed, 1240));

        await _flightLogRepository.InsertManyAsync([log4, log5, log6, log8, log9, log10]);

        /* Results of the sessions (UC-22 step 8) */

        Mark(firstHover, (TestObjectiveResult.Passed, f16));
        firstHover.Complete();
        weatherCheck.Cancel("Wind 28 km/h, above the 15 km/h test limit.");
        Mark(failsafeTrials, (TestObjectiveResult.Passed, f17), (TestObjectiveResult.Passed, f18));
        failsafeTrials.Complete();
        Mark(batteryRth1, (TestObjectiveResult.Passed, f20), (TestObjectiveResult.Passed, f20));
        batteryRth1.SetNotes("Flight #19 ended with a propeller strike after a hard landing; the log is incomplete.");
        batteryRth1.Complete();
        Mark(posHold2, (TestObjectiveResult.Passed, f22), (TestObjectiveResult.Passed, f21), (TestObjectiveResult.Passed, f22));
        posHold2.Complete();
        Mark(guestFlights, (TestObjectiveResult.Passed, f23), (TestObjectiveResult.Passed, null));
        guestFlights.Complete();

        // Flights refer to the sessions and objectives to the flights: EF Core inserts them in that order.
        await _testSessionRepository.InsertManyAsync(
            [firstHover, weatherCheck, failsafeTrials, batteryRth1, posHold2, guestFlights, batteryRth2]);
    }

    /// <summary>Marks the objectives in order; the evidence flights belong to the session.</summary>
    private static void Mark(TestSession session, params (TestObjectiveResult Result, Flight? Evidence)[] results)
    {
        var objectives = session.Objectives.OrderBy(o => o.Position).ToList();
        var flightIds = results.Where(r => r.Evidence != null).Select(r => r.Evidence!.Id).ToList();
        for (var i = 0; i < results.Length; i++)
        {
            session.MarkObjective(objectives[i].Id, results[i].Result, results[i].Evidence?.Id, flightIds);
        }
    }

    private async Task CreateUserIfMissingAsync(string userName, string name, string? surname, string role,
        string initialPassword, bool isActive = true)
    {
        if (await _userManager.FindByNameAsync(userName) != null)
        {
            return;
        }

        var user = new IdentityUser(_guidGenerator.Create(), userName, $"{userName}@atmaca.local")
        {
            Name = name,
            Surname = surname
        };
        user.SetIsActive(isActive);
        (await _userManager.CreateAsync(user, initialPassword)).CheckErrors();
        user.MarkPasswordAsTemporary();
        (await _userManager.UpdateAsync(user)).CheckErrors();
        (await _userManager.AddToRoleAsync(user, role)).CheckErrors();
    }

    /// <summary>Local time in Turkey (UTC+3 all year since 2016) converted to UTC.</summary>
    private static DateTime Tr(int year, int month, int day, int hour = 0, int minute = 0)
    {
        return new DateTime(year, month, day, hour, minute, 0, DateTimeKind.Utc).AddHours(-3);
    }

    private static BatteryRthRule Battery(double returnCostK)
    {
        // SCN-03: C = 3000 mAh, r = 20 %, L = 150 mAh; debounce 2 s (NFR-R6), warning 5 s.
        return new BatteryRthRule(nominalCapacityC: 3000, landingReserveR: 0.20, landingAllowanceL: 150,
            returnCostK: returnCostK, confirmTime: 2.0, warningTime: 5.0, criticalCellVoltage: 3.3);
    }

    private static ReturnSettings OwnerReturn(double rthAltitude)
    {
        return new ReturnSettings(rthAltitude: rthAltitude, fenceReturnAltitude: 30, trackbackDistance: 300,
            slowdownAltitude: 10, landingSpeedHigh: 2.0, landingSpeedLow: 1.0, failsafeMinDistance: 5,
            globalMaxAltitude: 120, easyMaxSpeed: 5, easyMaxClimbRate: 2);
    }

    private static ReturnSettings GuestReturn(double rthAltitude, double fenceReturnAltitude, double easyMaxSpeed)
    {
        return new ReturnSettings(rthAltitude: rthAltitude, fenceReturnAltitude: fenceReturnAltitude,
            trackbackDistance: 300, slowdownAltitude: 10, landingSpeedHigh: 2.0, landingSpeedLow: 1.0,
            failsafeMinDistance: 5, globalMaxAltitude: 120, easyMaxSpeed: easyMaxSpeed, easyMaxClimbRate: 1);
    }

    private ConfigurationScript DemoScript(SafetyParameterSet set, Drone drone, DateTime generatedAt)
    {
        var script = _scriptGenerator.Generate(set, null, DemoFirmwareVersion, 0);
        return new ConfigurationScript(_guidGenerator.Create(), set.Id, drone.Id, script.Template.FirmwareSeries, 0,
            script.Text, script.Hash, generatedAt, "kaan");
    }

    private static void SetCreationTime(SafetyParameterSet set, DateTime time)
    {
        ObjectHelper.TrySetProperty(set, x => x.CreationTime, () => time);
    }

    private TestSession Session(string name, DateTime start, DateTime? end, string field, double? windSpeed,
        double? windGust, double? temperature, (int Passed, int Total)? checklist,
        params (string? CriterionId, string Description)[] objectives)
    {
        return new TestSession(_guidGenerator.Create(), name, start, field)
            .MarkSynthetic()
            .SetTimes(start, end)
            .SetPeople("umut", "ali")
            .SetConditions(windSpeed, windGust, temperature)
            .SetChecklist(checklist?.Passed, checklist?.Total)
            .SetObjectives(objectives.Select(o => (_guidGenerator.Create(), o.CriterionId, o.Description)));
    }

    private FlightLog AnalysedLog(Drone drone, string fileName, DateTime uploadedAt, long fileSize,
        double? framesLostPercent = null, string? warning = null)
    {
        var checksum = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes("atmaca-demo:" + fileName)));
        var log = new FlightLog(_guidGenerator.Create(), fileName, checksum, fileSize, "demo/" + fileName, uploadedAt,
            drone.Id);
        log.StartDecoding();
        log.StartAnalysing(DemoFirmwareVersion, framesLostPercent ?? 0, isSynthetic: true);
        log.CompleteAnalysis(warning);
        return log;
    }

    private Flight NewFlight(FlightLog log, Drone drone, int number, int indexInLog, DateTime start, int durationSeconds,
        double maxDistance, double maxAltitude, double consumedMah, FlightResult result, HomePoint home)
    {
        return log.AddFlight(_guidGenerator.Create(), number, indexInLog, drone.Id, start, home)
            .SetSummary(TimeSpan.FromSeconds(durationSeconds), maxDistance, maxAltitude, consumedMah)
            .SetResult(result);
    }

    private void AddEvents(Flight flight, params (double Time, FlightEventType Type, string? Reason)[] events)
    {
        foreach (var (time, type, reason) in events)
        {
            flight.AddEvent(_guidGenerator.Create(), time, type, reason);
        }
    }

    /// <summary>An event with a position <paramref name="metres"/> north of home (one degree of latitude ≈ 111 320 m).</summary>
    private void AddEventNorthOfHome(Flight flight, double time, FlightEventType type, double metres)
    {
        flight.AddEvent(_guidGenerator.Create(), time, type, null,
            flight.HomePoint.Latitude + metres / 111_320.0, flight.HomePoint.Longitude);
    }

    private void AddHoverEvents(Flight flight, int durationSeconds)
    {
        AddEvents(flight, (0, FlightEventType.Arm, null), (3, FlightEventType.ModeChange, "EASY"),
            (380, FlightEventType.ModeChange, "NORMAL"), (470, FlightEventType.ModeChange, "LAND"),
            (470, FlightEventType.Landing, null), (durationSeconds, FlightEventType.Disarm, null));
    }

    /// <summary>Adds metrics with the default thresholds of the success criteria.</summary>
    private void AddMetrics(Flight flight, params (MetricDefinition Definition, double Value)[] metrics)
    {
        foreach (var (definition, value) in metrics)
        {
            var threshold = definition.DefaultThreshold;
            flight.AddMetric(_guidGenerator.Create(), definition.Name, value, definition.Unit, threshold,
                threshold.HasValue ? definition.IsMet(value, threshold.Value) : null);
        }
    }
}
