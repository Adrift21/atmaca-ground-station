using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Atmaca.GroundStation.Metrics;
using Atmaca.GroundStation.Pilots;
using Shouldly;
using Volo.Abp.Content;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Modularity;
using Xunit;

namespace Atmaca.GroundStation.Flights;

/// <summary>UC-20: the data of the flight analysis page.</summary>
public abstract class FlightAnalysisAppServiceTests<TStartupModule> : GroundStationApplicationTestBase<TStartupModule>
    where TStartupModule : IAbpModule
{
    private readonly IFlightAppService _flightAppService;
    private readonly IFlightLogAppService _flightLogAppService;

    protected FlightAnalysisAppServiceTests()
    {
        _flightAppService = GetRequiredService<IFlightAppService>();
        _flightLogAppService = GetRequiredService<IFlightLogAppService>();
    }

    private async Task<FlightLogDto> UploadAndAnalyseAsync(string name, bool withGuestPark = false)
    {
        var options = await _flightLogAppService.GetUploadOptionsAsync();
        var elif = options.Pilots.Single(p => p.Name == "elif");
        var path = Path.Combine(AppContext.BaseDirectory, "samples", name + ".csv");
        var input = new UploadFlightLogDto
        {
            File = new RemoteStreamContent(new MemoryStream(await File.ReadAllBytesAsync(path)), name + ".csv")
        };
        if (withGuestPark)
        {
            input.PilotId = elif.Id;
            input.BatteryId = options.Batteries.Single(b => b.Name.StartsWith("B1")).Id;
            input.SafetyParameterSetId = elif.SafetyParameterSetId;
        }

        return await _flightLogAppService.AnalyseAsync((await _flightLogAppService.UploadAsync(input)).Id);
    }

    [Fact]
    public async Task Demo_Flight_Shows_Its_Links_Events_And_Metrics_Without_Telemetry()
    {
        var flight = await _flightAppService.GetAnalysisAsync(23);

        flight.PilotName.ShouldBe("elif");
        flight.PilotType.ShouldBe(PilotType.Guest);
        flight.BatteryLabel.ShouldBe("B1");
        flight.TestSessionName.ShouldBe("Guest flights");
        flight.LogFileName.ShouldBe("LOG00010.TXT");
        flight.ParameterSet.ShouldNotBeNull();
        (flight.ParameterSet.Name, flight.ParameterSet.Version, flight.ParameterSet.Type).ShouldBe(("Guest – Park", 2, PilotType.Guest));
        (flight.ParameterSet.FenceRadius, flight.ParameterSet.ReleaseRadius, flight.ParameterSet.FenceAltitude).ShouldBe((50.0, 35.0, 30.0));
        flight.Events.Select(e => e.Time).ShouldBeInOrder(SortDirection.Ascending);
        flight.Events.ShouldContain(e => e.Type == FlightEventType.FenceBreach);
        flight.Metrics[0].Name.ShouldBe(MetricNames.HoverDriftRms);
        flight.Metrics[^1].Name.ShouldBe(MetricNames.ChargeUsed);
        flight.Telemetry.ShouldBeNull();
        flight.TouchdownLatitude.ShouldBeNull();
    }

    [Fact]
    public async Task Analysed_Flight_Has_Telemetry_Relative_To_The_Arming()
    {
        await UploadAndAnalyseAsync("guest_fence", withGuestPark: true);

        var flight = await _flightAppService.GetAnalysisAsync(24);

        var telemetry = flight.Telemetry.ShouldNotBeNull();
        telemetry.SampleCount.ShouldBe(528);
        telemetry.Time.Length.ShouldBe(528); // short enough to draw every sample
        telemetry.Time[0].ShouldBe(0);
        telemetry.Time[^1].ShouldBe(52.7);
        telemetry.Charge[0].ShouldBe(0);
        telemetry.Distance.Max().ShouldBe(60.7, tolerance: 0.15);
        telemetry.Mode.Distinct().ShouldBe([FlightMode.Easy, FlightMode.Rth, FlightMode.Land]);
        new[] { telemetry.Latitude.Length, telemetry.Longitude.Length, telemetry.Altitude.Length, telemetry.GroundSpeed.Length,
            telemetry.Voltage.Length, telemetry.Current.Length, telemetry.Mode.Length }.ShouldAllBe(n => n == 528);
        (flight.TouchdownLatitude, flight.TouchdownLongitude).ShouldBe((telemetry.Latitude[^2], telemetry.Longitude[^2]));
        flight.Events.Single(e => e.Type == FlightEventType.FenceBreach).Time.ShouldBe(18.7);
        flight.LogStatus.ShouldBe(FlightLogStatus.AnalyzedWithWarnings);
    }

    [Fact]
    public async Task Long_Flight_Is_Downsampled_For_Display()
    {
        await UploadAndAnalyseAsync("battery_rth");

        var telemetry = (await _flightAppService.GetAnalysisAsync(24)).Telemetry.ShouldNotBeNull();

        telemetry.SampleCount.ShouldBe(3685);
        telemetry.Time.Length.ShouldBeInRange(1800, FlightAppService.MaxDisplayPoints);
        telemetry.Time.ShouldBeInOrder(SortDirection.Ascending);
        telemetry.Time[^1].ShouldBe(368.4);
    }

    [Fact]
    public async Task Statistics_Of_A_Selected_Range_Use_Every_Sample()
    {
        await UploadAndAnalyseAsync("guest_fence", withGuestPark: true);
        var flight = await _flightAppService.GetAnalysisAsync(24);

        // From the first exceedance of R (17.7 s after the arming) to just before the release.
        var stats = await _flightAppService.GetSegmentStatisticsAsync(flight.Id, 17.65, 27.95);

        stats.ShouldNotBeNull();
        stats.SampleCount.ShouldBe(103);
        stats.From.ShouldBe(17.7, tolerance: 1e-9);
        stats.To.ShouldBe(27.9, tolerance: 1e-9);
        stats.MaxDistance.ShouldBe(60.7, tolerance: 0.15);
        (await _flightAppService.GetSegmentStatisticsAsync(flight.Id, 100, 200)).ShouldBeNull();
    }

    [Fact]
    public async Task Notes_And_Tags_Are_Saved()
    {
        var flight = await _flightAppService.GetAnalysisAsync(22);

        var returned = await _flightAppService.UpdateNotesAsync(flight.Id,
            new UpdateFlightNotesDto { Notes = "  Gusty wind after 5 min. ", Tags = "hover, PID ,, Hover" });

        (returned.Notes, returned.Tags).ShouldBe(("Gusty wind after 5 min.", "hover, PID"));
        var saved = await _flightAppService.GetAnalysisAsync(22);
        saved.Notes.ShouldBe("Gusty wind after 5 min.");
        saved.Tags.ShouldBe("hover, PID");
    }

    [Fact]
    public async Task Unknown_Flight_Number_Is_Not_Found()
    {
        await Should.ThrowAsync<EntityNotFoundException>(() => _flightAppService.GetAnalysisAsync(999));
    }
}
