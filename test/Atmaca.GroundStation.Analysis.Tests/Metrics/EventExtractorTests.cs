using System.Globalization;
using System.Linq;
using Atmaca.GroundStation.Flights;
using Shouldly;
using Xunit;

namespace Atmaca.GroundStation.Analysis.Metrics;

public class EventExtractorTests
{
    /// <summary>Formats events like the tuples printed by metrics_ref.events().</summary>
    private static string[] Events(string name) =>
        EventExtractor.Extract(new FlightTrack(SampleFiles.Read(name)))
            .Select(e => string.Create(CultureInfo.InvariantCulture, $"{e.Kind} {e.Time} {e.Detail}").TrimEnd())
            .ToArray();

    [Fact]
    public void Battery_Rth_Matches_The_Reference()
    {
        Events("battery_rth").ShouldBe(["Arm 0.1", "ModeChange 306.7 RTH", "RthStart 306.7 BATTERY", "Disarm 368.5"]);
    }

    [Fact]
    public void Failsafe_Rth_Matches_The_Reference()
    {
        Events("failsafe_rth").ShouldBe([
            "Arm 0.1", "LinkLost 35.1", "ModeChange 35.6 RTH", "RthStart 35.6 FAILSAFE", "Failsafe 35.6",
            "ModeChange 57.9 NORMAL", "Disarm 98.3"
        ]);
    }

    [Fact]
    public void Guest_Fence_Matches_The_Reference()
    {
        Events("guest_fence").ShouldBe([
            "Arm 0.1", "ModeChange 19.6 RTH", "RthStart 19.6 FENCE", "ModeChange 28.1 EASY", "ModeChange 43.7 LAND",
            "Disarm 52.8"
        ]);
    }

    [Fact]
    public void Hover_Matches_The_Reference()
    {
        Events("hover_after_tuning").ShouldBe(["Arm 0.1", "ModeChange 76.2 NORMAL", "ModeChange 93 LAND", "Disarm 102.3"]);
    }

    [Fact]
    public void Rth_Without_Reason_Was_Started_By_The_Pilot()
    {
        var track = new TrackBuilder().Then(s => s with { FlightMode = FlightMode.Rth }).Build();

        EventExtractor.Extract(track).ShouldContain(new TrackEvent(TrackEventKind.RthStart, 0.1, "PILOT", 1));
    }
}
