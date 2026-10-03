using System;
using System.Linq;
using System.Threading.Tasks;
using Atmaca.GroundStation.Data;
using Atmaca.GroundStation.Flights;
using Atmaca.GroundStation.Metrics;
using Atmaca.GroundStation.ParameterSets;
using Atmaca.GroundStation.Pilots;
using Shouldly;
using Volo.Abp.Data;
using Volo.Abp.Domain.Repositories;
using Xunit;

namespace Atmaca.GroundStation.EntityFrameworkCore.Domains;

/// <summary>Mapping of the domain model and consistency of the seeded mock-up data.</summary>
[Collection(GroundStationTestConsts.CollectionDefinitionName)]
public class DemoDataSeedTests : GroundStationEntityFrameworkCoreTestBase
{
    private readonly IRepository<FlightLog, Guid> _flightLogRepository;
    private readonly IRepository<SafetyParameterSet, Guid> _parameterSetRepository;
    private readonly IRepository<PilotProfile, Guid> _pilotProfileRepository;
    private readonly IRepository<TelemetrySample> _sampleRepository;

    public DemoDataSeedTests()
    {
        _flightLogRepository = GetRequiredService<IRepository<FlightLog, Guid>>();
        _parameterSetRepository = GetRequiredService<IRepository<SafetyParameterSet, Guid>>();
        _pilotProfileRepository = GetRequiredService<IRepository<PilotProfile, Guid>>();
        _sampleRepository = GetRequiredService<IRepository<TelemetrySample>>();
    }

    [Fact]
    public async Task Both_Transmitter_Profiles_Exist()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var guest = await _pilotProfileRepository.GetAsync(p => p.Name == PilotProfileConsts.GuestProfileName);
            guest.AllowedModes.ShouldBe(AllowedFlightModes.Easy);
            guest.FenceAlwaysOn.ShouldBeTrue();

            var owner = await _pilotProfileRepository.GetAsync(p => p.Name == PilotProfileConsts.OwnerProfileName);
            owner.AllowedModes.ShouldBe(AllowedFlightModes.Easy | AllowedFlightModes.Normal | AllowedFlightModes.Sport);
        });
    }

    [Fact]
    public async Task Flight_Log_Aggregate_Loads_With_Flights_Events_And_Metrics()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var logs = await _flightLogRepository.GetListAsync(includeDetails: true);

            logs.Count.ShouldBe(6);
            logs.SelectMany(l => l.Flights).Select(f => f.Number).OrderBy(n => n).ShouldBe(Enumerable.Range(16, 8));

            // LOG00006: two flights, frames lost → analysed with warnings
            var log6 = logs.Single(l => l.FileName == "LOG00006.TXT");
            log6.Status.ShouldBe(FlightLogStatus.AnalyzedWithWarnings);
            log6.FramesLostPercent.ShouldBe(3.4);
            log6.Flights.Select(f => f.IndexInLog).OrderBy(i => i).ShouldBe([1, 2]);

            // Flight #23 (SCN-01): fence breach and release, all criteria passed
            var f23 = logs.SelectMany(l => l.Flights).Single(f => f.Number == 23);
            f23.HomePoint.Latitude.ShouldBe(41.17104);
            f23.Events.ShouldContain(e => e.Type == FlightEventType.FenceBreach);
            f23.Events.ShouldContain(e => e.Type == FlightEventType.RthStart && e.Reason == "FENCE");
            f23.Metrics.Single(m => m.Name == MetricNames.FenceResponse).Value.ShouldBe(0.7);
            f23.Metrics.Where(m => m.Passed != null).ShouldAllBe(m => m.Passed == true);

            // Flight #21: hover drift above the SC-2 limits
            var f21 = logs.SelectMany(l => l.Flights).Single(f => f.Number == 21);
            f21.Metrics.Single(m => m.Name == MetricNames.HoverDriftRms).Passed.ShouldBe(false);
            f21.OverallResult.ShouldBe(FlightResult.Fail);
        });
    }

    [Fact]
    public async Task Parameter_Set_Versions_Form_A_Chain()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var owner = (await _parameterSetRepository.GetListAsync(s => s.Name == "Owner – Field"))
                .OrderBy(s => s.Version).ToList();

            owner.Select(s => s.Version).ShouldBe([1, 2, 3, 4]);
            owner[0].PreviousVersionId.ShouldBeNull();
            for (var i = 1; i < owner.Count; i++)
            {
                owner[i].PreviousVersionId.ShouldBe(owner[i - 1].Id);
            }

            // SCN-03 values of the latest version
            owner[3].BatteryRthRule.Threshold(320).ShouldBe(1962, tolerance: 1e-9);

            // SCN-07: guest rule fence-return altitude < H − m holds for the picnic set
            var picnic = await _parameterSetRepository.GetAsync(s => s.Name == "Guest – Picnic");
            picnic.ReturnSettings.FenceReturnAltitude
                .ShouldBeLessThan(picnic.FenceRule.AltitudeH - picnic.FenceRule.ReleaseMarginM);
        });
    }

    [Fact]
    public async Task Seeding_Twice_Does_Not_Duplicate_Data()
    {
        await GetRequiredService<IDataSeeder>().SeedAsync();

        await WithUnitOfWorkAsync(async () =>
        {
            (await _flightLogRepository.GetCountAsync()).ShouldBe(6);
            (await _parameterSetRepository.GetCountAsync()).ShouldBe(7);
            (await _pilotProfileRepository.GetCountAsync()).ShouldBe(2);
        });
    }

    [Fact]
    public async Task Telemetry_Samples_Are_Stored_By_Flight_And_Index()
    {
        var flightId = await WithUnitOfWorkAsync(async () =>
            (await _flightLogRepository.GetListAsync(includeDetails: true))
            .SelectMany(l => l.Flights).Single(f => f.Number == 16).Id);

        await WithUnitOfWorkAsync(async () =>
        {
            await _sampleRepository.InsertManyAsync(Enumerable.Range(0, 3).Select(i =>
                new TelemetrySample(flightId, i, 0.1 * (i + 1))
                {
                    Armed = true,
                    Latitude = 41.17,
                    Longitude = 29.6,
                    Altitude = 0.2 * (i + 1),
                    FlightMode = FlightMode.Easy,
                    RcLinkOk = true,
                    GpsSats = 14
                }), autoSave: true);
        });

        await WithUnitOfWorkAsync(async () =>
        {
            var samples = await _sampleRepository.GetListAsync(s => s.FlightId == flightId);
            samples.OrderBy(s => s.Index).Select(s => s.Altitude).ShouldBe([0.2, 0.4, 0.6], tolerance: 1e-9);
            samples.ShouldAllBe(s => s.FlightMode == FlightMode.Easy && s.GpsSats == 14);
        });
    }

    [Fact]
    public void Demo_Data_Is_Enabled_By_Default()
    {
        new GroundStationDemoDataOptions().IsEnabled.ShouldBeTrue();
    }
}
