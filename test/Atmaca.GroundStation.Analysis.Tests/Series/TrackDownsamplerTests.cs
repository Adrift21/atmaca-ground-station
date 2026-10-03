using System;
using System.Linq;
using Atmaca.GroundStation.Analysis.Metrics;
using Atmaca.GroundStation.Flights;
using Shouldly;
using Xunit;

namespace Atmaca.GroundStation.Analysis.Series;

public class TrackDownsamplerTests
{
    private static FlightTrack Load(string name) => new(SampleFiles.Read(name));

    [Fact]
    public void Short_Flight_Keeps_Every_Sample()
    {
        var track = new TrackBuilder().Then(9, s => s).Build();

        TrackDownsampler.Select(track, 10).ShouldBe(Enumerable.Range(0, 10));
    }

    [Fact]
    public void Long_Flight_Is_Reduced_To_About_The_Maximum()
    {
        var track = Load("battery_rth"); // 3685 samples

        var indices = TrackDownsampler.Select(track, 1000);

        indices.Count.ShouldBeInRange(900, 1020);
        indices.ShouldBeInOrder(SortDirection.Ascending);
        indices.Distinct().Count().ShouldBe(indices.Count);
        indices[0].ShouldBe(0);
        indices[^1].ShouldBe(track.Count - 1);
    }

    [Fact]
    public void Mode_Changes_Disarm_And_Extremes_Are_Kept()
    {
        var track = Load("guest_fence");
        var maxAltitude = Enumerable.Range(0, track.Count).MaxBy(i => track[i].Altitude);
        var maxDistance = Enumerable.Range(0, track.Count).MaxBy(i => track.Distance(i));

        var indices = TrackDownsampler.Select(track, 50, keep: [123]);

        for (var i = 1; i < track.Count; i++)
        {
            if (track[i].FlightMode != track[i - 1].FlightMode || track[i].Armed != track[i - 1].Armed)
            {
                indices.ShouldContain(i - 1);
                indices.ShouldContain(i);
            }
        }

        indices.ShouldContain(maxAltitude);
        indices.ShouldContain(maxDistance);
        indices.ShouldContain(123);
    }

    [Fact]
    public void Kept_Indices_Outside_The_Track_Are_Ignored()
    {
        var track = new TrackBuilder().Then(20, s => s with { FlightMode = FlightMode.Easy }).Build();

        TrackDownsampler.Select(track, 5, keep: [-1, 99]).ShouldAllBe(i => i >= 0 && i < track.Count);
    }

    [Fact]
    public void At_Least_Two_Points()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => TrackDownsampler.Select(Load("guest_fence"), 1));
    }
}
