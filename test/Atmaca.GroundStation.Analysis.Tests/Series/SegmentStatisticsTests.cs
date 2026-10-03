using Atmaca.GroundStation.Analysis.Metrics;
using Shouldly;
using Xunit;

namespace Atmaca.GroundStation.Analysis.Series;

public class SegmentStatisticsTests
{
    [Fact]
    public void Statistics_Of_The_Samples_In_The_Range()
    {
        // 0.0 … 1.0 s: 1 m north per sample, climbing 0.5 m per sample, 10 mAh per sample.
        var track = new TrackBuilder()
            .Then(10, s => TrackBuilder.North(s, 1) with
            {
                Altitude = s.Altitude + 0.5, GroundSpeed = 10, Voltage = 24 - s.Time, Current = 20, MahDrawn = s.MahDrawn + 10
            })
            .Build();

        var stats = SegmentStatistics.Calculate(track, 0.2, 0.6);

        stats.ShouldNotBeNull();
        (stats.Start, stats.End, stats.SampleCount).ShouldBe((0.2, 0.6, 5));
        stats.Duration.ShouldBe(0.4, 1e-9);
        stats.DistanceTravelled.ShouldBe(4, 1e-6);
        stats.MaxDistance.ShouldBe(6, 1e-6);
        (stats.MinAltitude, stats.MaxAltitude, stats.MeanAltitude).ShouldBe((1.0, 3.0, 2.0));
        (stats.MaxGroundSpeed, stats.MeanGroundSpeed).ShouldBe((10.0, 10.0));
        stats.MinVoltage.ShouldBe(23.5, 1e-9);
        (stats.MaxCurrent, stats.MeanCurrent).ShouldBe((20.0, 20.0));
        stats.ChargeUsed.ShouldBe(40);
    }

    [Fact]
    public void Reversed_Range_Is_Accepted()
    {
        var track = new TrackBuilder().Then(10, s => s).Build();

        SegmentStatistics.Calculate(track, 0.6, 0.2)!.SampleCount.ShouldBe(5);
    }

    [Fact]
    public void Empty_Range_Has_No_Statistics()
    {
        var track = new TrackBuilder().Then(10, s => s).Build();

        SegmentStatistics.Calculate(track, 5, 6).ShouldBeNull();
    }
}
