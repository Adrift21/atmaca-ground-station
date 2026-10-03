using System;
using Atmaca.GroundStation.Analysis.Flights;
using Shouldly;
using Xunit;

namespace Atmaca.GroundStation.Analysis.Metrics;

public class FlightTrackTests
{
    [Fact]
    public void Positions_Are_Relative_To_The_First_Sample_Of_The_Flight()
    {
        var log = new[]
        {
            TrackBuilder.Home with { Armed = false },
            TrackBuilder.North(TrackBuilder.Home, 10) with { Time = 0.1 },
            TrackBuilder.North(TrackBuilder.Home, 13) with { Time = 0.2 }
        };

        var track = FlightTrack.Of(log, new FlightSegment(1, 3));

        track.Count.ShouldBe(2);
        track[0].Time.ShouldBe(0.1);
        track.Distance(0).ShouldBe(0);
        track.Y(1).ShouldBe(3, tolerance: 1e-6);
        track.X(1).ShouldBe(0);
        track.Distance(1).ShouldBe(3, tolerance: 1e-6);
    }

    [Fact]
    public void Closest_Sample_Prefers_The_Earlier_One_On_A_Tie()
    {
        var track = new TrackBuilder().Then(2, s => s).Build();

        track.IndexClosestTo(0.05).ShouldBe(0);
        track.IndexClosestTo(0.16).ShouldBe(2);
        track.IndexClosestTo(-5).ShouldBe(0);
    }

    [Fact]
    public void A_Flight_Needs_Samples()
    {
        Should.Throw<ArgumentException>(() => new FlightTrack([]));
    }
}
