using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Atmaca.GroundStation.Metrics;
using Atmaca.GroundStation.ParameterSets;
using Atmaca.GroundStation.Pilots;
using Atmaca.GroundStation.TestSessions;
using Shouldly;
using Volo.Abp;
using Volo.Abp.BlobStoring;
using Volo.Abp.Content;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Modularity;
using Xunit;

namespace Atmaca.GroundStation.Flights;

/// <summary>UC-18/UC-19 with the synthetic flights of samples/ (normalized CSV import).</summary>
public abstract class FlightLogAppServiceTests<TStartupModule> : GroundStationApplicationTestBase<TStartupModule>
    where TStartupModule : IAbpModule
{
    private readonly IFlightLogAppService _flightLogAppService;
    private readonly IFlightAppService _flightAppService;
    private readonly IRepository<TelemetrySample> _sampleRepository;
    private readonly IRepository<FlightLog, Guid> _flightLogRepository;

    protected FlightLogAppServiceTests()
    {
        _flightLogAppService = GetRequiredService<IFlightLogAppService>();
        _flightAppService = GetRequiredService<IFlightAppService>();
        _sampleRepository = GetRequiredService<IRepository<TelemetrySample>>();
        _flightLogRepository = GetRequiredService<IRepository<FlightLog, Guid>>();
    }

    private static string SamplePath(string fileName) => Path.Combine(AppContext.BaseDirectory, "samples", fileName);

    private Task<FlightLogDto> UploadAsync(byte[] content, string fileName, Action<UploadFlightLogDto>? metadata = null)
    {
        var input = new UploadFlightLogDto { File = new RemoteStreamContent(new MemoryStream(content), fileName) };
        metadata?.Invoke(input);
        return _flightLogAppService.UploadAsync(input);
    }

    private Task<FlightLogDto> UploadSampleAsync(string name, Action<UploadFlightLogDto>? metadata = null) =>
        UploadAsync(File.ReadAllBytes(SamplePath(name + ".csv")), name + ".csv", metadata);

    private Task<int> CountSamplesAsync(Guid flightId) =>
        WithUnitOfWorkAsync(() => _sampleRepository.CountAsync(s => s.FlightId == flightId));

    [Fact]
    public async Task Synthetic_Flight_Is_Stored_Analysed_And_Linked_To_The_Upload_Metadata()
    {
        var options = await _flightLogAppService.GetUploadOptionsAsync();
        var elif = options.Pilots.Single(p => p.Name == "elif");
        var b1 = options.Batteries.Single(b => b.Name.StartsWith("B1"));
        var session = options.TestSessions.Single(s => s.Name == "Guest flights");
        options.Extensions.ShouldBe([".csv", ".txt", ".bbl", ".bfl"], ignoreOrder: true);
        options.Pilots.ShouldNotContain(p => p.Name == "Pilot #5"); // erased pilots do not fly any more

        var uploaded = await UploadSampleAsync("guest_fence", input =>
        {
            input.PilotId = elif.Id;
            input.BatteryId = b1.Id;
            input.TestSessionId = session.Id;
            input.SafetyParameterSetId = elif.SafetyParameterSetId;
            input.Notes = "SCN-01 replay";
        });

        uploaded.Status.ShouldBe(FlightLogStatus.Uploaded);
        uploaded.HasOriginal.ShouldBeTrue();
        uploaded.Checksum.Length.ShouldBe(64);
        uploaded.FileSize.ShouldBe(new FileInfo(SamplePath("guest_fence.csv")).Length);

        var analysed = await _flightLogAppService.AnalyseAsync(uploaded.Id);

        // A normalized CSV has no firmware version and no start time (Figure 11: unknown firmware → warnings).
        analysed.Status.ShouldBe(FlightLogStatus.AnalyzedWithWarnings);
        analysed.StatusMessage!.ShouldContain("firmware version is unknown");
        var flight = analysed.Flights.ShouldHaveSingleItem();
        flight.Number.ShouldBe(24);
        flight.MaxDistance.ShouldBe(60.7, tolerance: 0.15);
        (await CountSamplesAsync(flight.Id)).ShouldBe(File.ReadAllLines(SamplePath("guest_fence.csv")).Length - 1);

        var listed = (await _flightAppService.GetListAsync(new GetFlightListInput { PilotId = elif.Id })).Items
            .Single(f => f.Number == 24);
        listed.BatteryLabel.ShouldBe("B1");
        listed.TestSessionName.ShouldBe("Guest flights");
        listed.ParameterSetName.ShouldBe("Guest – Park");
        listed.IsSynthetic.ShouldBeTrue("a normalized CSV import is synthetic");
        analysed.IsSynthetic.ShouldBeTrue();

        // Evaluated against Guest – Park v2 (R 50 m, H 30 m) and B1 (3000 mAh), see samples/guest_fence.truth.json.
        flight.OverallResult.ShouldBe(FlightResult.Pass);
        listed.OverallResult.ShouldBe(FlightResult.Pass);
        var stored = await WithUnitOfWorkAsync(async () => (await _flightLogRepository.GetAsync(uploaded.Id)).Flights.Single());
        stored.Events.OrderBy(e => e.Time).Select(e => (e.Type, e.Time)).ShouldBe([
            (FlightEventType.Arm, 0), (FlightEventType.FenceBreach, 18.7), (FlightEventType.RthStart, 19.5),
            (FlightEventType.FenceRelease, 28), (FlightEventType.Landing, 43.6), (FlightEventType.Disarm, 52.7)
        ]);
        stored.Events.ShouldAllBe(e => e.Latitude != null && e.Longitude != null);
        var response = stored.Metrics.Single(m => m.Name == MetricNames.FenceResponse);
        response.Value.ShouldBe(0.8, tolerance: 1e-9);
        (response.Unit, response.Threshold, response.Passed).ShouldBe(("s", 1.0, true));
        stored.Metrics.Select(m => m.Name).ShouldBe([
            MetricNames.FenceResponse, MetricNames.FenceOvershootHorizontal, MetricNames.FenceOvershootVertical,
            MetricNames.RemainingCapacity, MetricNames.ChargeUsed
        ], ignoreOrder: true);
    }

    [Fact]
    public async Task Flight_Without_Parameter_Set_Is_Evaluated_With_A_Warning()
    {
        var analysed = await _flightLogAppService.AnalyseAsync((await UploadSampleAsync("guest_fence")).Id);

        analysed.Status.ShouldBe(FlightLogStatus.AnalyzedWithWarnings);
        analysed.StatusMessage!.ShouldContain(
            "Flight #24: A fence RTH started at 19.5 s, but the flight has no safety parameter set");
        analysed.Flights.Single().OverallResult.ShouldBe(FlightResult.Warnings);
    }

    [Fact]
    public async Task Without_A_Chosen_Set_The_Flight_Uses_The_Set_Loaded_On_The_Drone()
    {
        // RAD P3: the set of the last script generated for the drone before the flight. The demo scripts are dated
        // November 2026, after this upload, so a script is generated now (slot 5: a new one, not the demo script).
        var sets = GetRequiredService<ISafetyParameterSetAppService>();
        var park = (await sets.GetListAsync()).Items.Single(s => s.Name == "Guest – Park");
        var scripts = GetRequiredService<IConfigurationScriptAppService>();
        var drone = (await scripts.GetOptionsAsync(park.Id)).Drones.Single();
        await scripts.GenerateAsync(park.Id, new GenerateConfigurationScriptDto { DroneId = drone.Id, FirmwareVersion = "9.1.0", FirstSlot = 5 });

        var options = await _flightLogAppService.GetUploadOptionsAsync();
        options.LoadedSets.ShouldHaveSingleItem().ShouldSatisfyAllConditions(
            l => l.SetName.ShouldBe("Guest – Park"), l => l.Version.ShouldBe(2));

        var analysed = await _flightLogAppService.AnalyseAsync((await UploadSampleAsync("guest_fence")).Id);

        (analysed.StatusMessage ?? "").ShouldNotContain("no safety parameter set");
        var flight = await _flightAppService.GetAnalysisAsync(analysed.Flights.Single().Number);
        flight.ParameterSet.ShouldNotBeNull().Name.ShouldBe("Guest – Park");
        flight.ParameterSet.Version.ShouldBe(2);
        flight.ParameterSetChosenAtUpload.ShouldBeFalse();
        flight.Metrics.ShouldContain(m => m.Name == MetricNames.FenceResponse);
    }

    [Fact]
    public async Task Tests_Run_At_The_Fixed_Point_Of_The_Timeline()
    {
        // TestClock: uploads happen from 1 October 2026 on, before every demo script (November 2026), whatever today
        // is. No fixed window after the epoch: the clock also counts the time the machine sleeps during a test run.
        var uploaded = await UploadSampleAsync("hover_after_tuning");
        var firstDemoScript = await WithUnitOfWorkAsync(async () =>
            (await GetRequiredService<IRepository<ConfigurationScript, Guid>>().GetListAsync()).Min(s => s.GeneratedAt));

        uploaded.UploadedAt.ShouldBeGreaterThanOrEqualTo(TestClock.Epoch);
        uploaded.UploadedAt.ShouldBeLessThan(firstDemoScript);
    }

    [Fact]
    public async Task Failed_Criterion_Fails_The_Flight()
    {
        var analysed = await _flightLogAppService.AnalyseAsync((await UploadSampleAsync("hover_before_tuning")).Id);

        // SC-2: drift RMS 1.9 m > 1.5 m.
        analysed.Flights.Single().OverallResult.ShouldBe(FlightResult.Fail);
        var stored = await WithUnitOfWorkAsync(async () => (await _flightLogRepository.GetAsync(analysed.Id)).Flights.Single());
        stored.Metrics.Single(m => m.Name == MetricNames.HoverDriftRms).Passed.ShouldBe(false);
    }

    [Fact]
    public async Task The_Same_File_Is_Accepted_Only_Once()
    {
        var first = await UploadSampleAsync("hover_after_tuning");
        await _flightLogAppService.AnalyseAsync(first.Id);

        var exception = await Should.ThrowAsync<BusinessException>(() => UploadSampleAsync("hover_after_tuning"));

        exception.Code.ShouldBe(GroundStationDomainErrorCodes.FlightLogDuplicate);
        exception.Data["Flights"].ShouldBe("#24");
    }

    [Fact]
    public async Task Unsupported_And_Empty_Files_Are_Rejected()
    {
        (await Should.ThrowAsync<BusinessException>(() => UploadAsync([1, 2, 3], "report.pdf")))
            .Code.ShouldBe(GroundStationDomainErrorCodes.FlightLogUnsupportedFileType);
        (await Should.ThrowAsync<BusinessException>(() => UploadAsync([], "LOG00011.TXT")))
            .Code.ShouldBe(GroundStationDomainErrorCodes.FlightLogEmpty);
    }

    [Fact]
    public async Task Inav_Log_Is_Kept_Unchanged_Until_The_Decoder_Is_Connected()
    {
        var content = Encoding.ASCII.GetBytes("H Product:Blackbox flight data recorder by Nicholas Sherlock\n");
        var uploaded = await UploadAsync(content, "LOG00011.TXT");

        var analysed = await _flightLogAppService.AnalyseAsync(uploaded.Id);

        analysed.Status.ShouldBe(FlightLogStatus.Failed);
        analysed.StatusMessage!.ShouldContain("blackbox_decode");
        analysed.Flights.ShouldBeEmpty();

        var original = await _flightLogAppService.GetOriginalFileAsync(uploaded.Id);
        original.FileName.ShouldBe("LOG00011.TXT");
        await using var stream = original.GetStream();
        using var copy = new MemoryStream();
        await stream.CopyToAsync(copy);
        copy.ToArray().ShouldBe(content);
    }

    [Fact]
    public async Task Reanalysis_Keeps_The_Flight_And_Replaces_Its_Telemetry()
    {
        var uploaded = await UploadSampleAsync("failsafe_rth");
        var first = (await _flightLogAppService.AnalyseAsync(uploaded.Id)).Flights.Single();

        var second = await _flightLogAppService.AnalyseAsync(uploaded.Id);

        var again = second.Flights.ShouldHaveSingleItem();
        again.Id.ShouldBe(first.Id);
        again.Number.ShouldBe(first.Number);
        (await CountSamplesAsync(again.Id)).ShouldBe(File.ReadAllLines(SamplePath("failsafe_rth.csv")).Length - 1);

        // Events and metrics are replaced, not added a second time.
        var stored = await WithUnitOfWorkAsync(async () => (await _flightLogRepository.GetAsync(uploaded.Id)).Flights.Single());
        stored.Events.Count(e => e.Type == FlightEventType.RthStart).ShouldBe(1);
        stored.Metrics.Count(m => m.Name == MetricNames.FailsafeResponse).ShouldBe(1);
        again.OverallResult.ShouldBe(FlightResult.Pass);
    }

    [Fact]
    public async Task Changed_File_Fails_The_Reanalysis_And_Leaves_The_Flights_Unchanged()
    {
        var uploaded = await UploadSampleAsync("battery_rth");
        var flight = (await _flightLogAppService.AnalyseAsync(uploaded.Id)).Flights.Single();
        var samples = await CountSamplesAsync(flight.Id);

        var blobName = await WithUnitOfWorkAsync(async () => (await _flightLogRepository.GetAsync(uploaded.Id)).BlobName);
        await GetRequiredService<IBlobContainer<FlightLogContainer>>()
            .SaveAsync(blobName, Encoding.ASCII.GetBytes("tampered"), overrideExisting: true);

        var analysed = await _flightLogAppService.AnalyseAsync(uploaded.Id);

        analysed.Status.ShouldBe(FlightLogStatus.Failed);
        analysed.StatusMessage!.ShouldContain("checksum");
        analysed.Flights.Single().Number.ShouldBe(flight.Number);
        (await CountSamplesAsync(flight.Id)).ShouldBe(samples);
    }

    [Fact]
    public async Task Each_Arming_Becomes_A_Flight()
    {
        // Two synthetic flights in one log, the second one 600 s later (a battery change on the field).
        var hover = File.ReadAllLines(SamplePath("hover_before_tuning.csv"));
        var fence = File.ReadAllLines(SamplePath("guest_fence.csv"));
        var shifted = fence.Skip(1).Select(line =>
        {
            var fields = line.Split(',');
            fields[0] = (double.Parse(fields[0], CultureInfo.InvariantCulture) + 600).ToString(CultureInfo.InvariantCulture);
            return string.Join(',', fields);
        });
        var content = Encoding.UTF8.GetBytes(string.Join('\n', hover.Concat(shifted)) + "\n");

        var analysed = await _flightLogAppService.AnalyseAsync((await UploadAsync(content, "two-flights.csv")).Id);

        analysed.Flights.Select(f => (f.IndexInLog, f.Number)).ShouldBe([(1, 24), (2, 25)]);
        analysed.Flights[1].MaxDistance.ShouldBe(60.7, tolerance: 0.15);
    }

    [Fact]
    public async Task Unreadable_Csv_Fails_With_The_Line_Number()
    {
        var lines = File.ReadAllLines(SamplePath("guest_fence.csv")).Take(4).ToArray();
        lines[2] = lines[2].Replace("41.17", "41,17x");
        var uploaded = await UploadAsync(Encoding.UTF8.GetBytes(string.Join('\n', lines)), "broken.csv");

        var analysed = await _flightLogAppService.AnalyseAsync(uploaded.Id);

        analysed.Status.ShouldBe(FlightLogStatus.Failed);
        analysed.StatusMessage!.ShouldContain("Line 3");
    }

    [Fact]
    public async Task Demo_Log_Without_Original_Cannot_Be_Analysed_And_Keeps_Its_Status()
    {
        var demo = (await _flightLogAppService.GetListAsync(new()))
            .Items.Single(l => l.FileName == "LOG00010.TXT");
        demo.HasOriginal.ShouldBeFalse();

        (await Should.ThrowAsync<BusinessException>(() => _flightLogAppService.AnalyseAsync(demo.Id)))
            .Code.ShouldBe(GroundStationDomainErrorCodes.FlightLogOriginalMissing);
        (await _flightLogAppService.GetAsync(demo.Id)).Status.ShouldBe(FlightLogStatus.Analyzed);
    }

    [Fact]
    public async Task Deleting_A_Wrong_Upload_Removes_Its_Flights_And_File()
    {
        var uploaded = await UploadSampleAsync("hover_after_tuning");
        var flight = (await _flightLogAppService.AnalyseAsync(uploaded.Id)).Flights.Single();

        await _flightLogAppService.DeleteAsync(uploaded.Id);

        (await _flightLogAppService.GetListAsync(new())).Items.ShouldNotContain(l => l.Id == uploaded.Id);
        (await _flightAppService.GetListAsync(new GetFlightListInput())).Items.ShouldNotContain(f => f.Id == flight.Id);
        (await CountSamplesAsync(flight.Id)).ShouldBe(0);

        // The same file can be uploaded again afterwards.
        (await UploadSampleAsync("hover_after_tuning")).Status.ShouldBe(FlightLogStatus.Uploaded);
    }
}
