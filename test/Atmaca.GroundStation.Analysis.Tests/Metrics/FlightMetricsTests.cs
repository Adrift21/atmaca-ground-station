using Atmaca.GroundStation.Flights;
using Shouldly;
using Xunit;

namespace Atmaca.GroundStation.Analysis.Metrics;

/// <summary>Cases of tools/metrics_ref.py that the synthetic flights do not reach.</summary>
public class FlightMetricsTests
{
    [Fact]
    public void Estimate_Return_Cost_Is_The_Median_Of_At_Least_Three_Flights()
    {
        FlightMetrics.EstimateReturnCost([0.9, 0.8, 1.1]).ShouldBe((0.9, 3));
        FlightMetrics.EstimateReturnCost([2.0, 0.5, 1.5, 1.0]).ShouldBe((1.25, 4));
    }

    [Fact]
    public void Estimate_Return_Cost_Ignores_Flights_Without_A_Value()
    {
        // metrics_ref.estimate_k keeps only truthy values: None and 0.0 are dropped.
        FlightMetrics.EstimateReturnCost([0.9, null, 0.0, 1.1]).ShouldBe((null, 2));
    }

    [Fact]
    public void Hover_Segment_May_Last_Until_The_End_Of_The_Log()
    {
        var track = new TrackBuilder().Then(210, s => s with { SticksCentered = true }).Build();

        FlightMetrics.HoverSegments(track).ShouldBe([(1, 211)]);
    }

    [Fact]
    public void Hover_Shorter_Than_20_Seconds_Is_Ignored()
    {
        var track = new TrackBuilder().Then(198, s => s with { SticksCentered = true }).Build();

        FlightMetrics.HoverSegments(track).ShouldBeEmpty();
    }

    [Fact]
    public void Hover_Needs_Easy_Mode_And_Arming()
    {
        var track = new TrackBuilder()
            .Then(250, s => s with { SticksCentered = true, FlightMode = FlightMode.Normal })
            .Build();

        FlightMetrics.HoverSegments(track).ShouldBeEmpty();
    }

    [Fact]
    public void Breach_Shorter_Than_The_Confirmation_Time_Is_No_Breach()
    {
        var track = new TrackBuilder()
            .Then(45, s => TrackBuilder.North(s, 1))  // 45 m
            .Then(s => TrackBuilder.North(s, 10))     // 55 m at 4.6 s
            .Then(8, s => s)                          // still outside at 5.4 s
            .Then(s => TrackBuilder.North(s, -10))    // back inside after 0.8 s
            .Build();

        FlightMetrics.Fence(track, radius: 50, confirm: 1.0).ShouldBeNull();
    }

    [Fact]
    public void Return_Cost_Is_Null_For_An_Rth_Started_At_Home()
    {
        // Climbing and descending without a horizontal leg: the reference would divide by zero.
        var track = new TrackBuilder()
            .Then(s => s with { FlightMode = FlightMode.Rth, GroundSpeed = 2 })
            .Then(5, s => s with { Altitude = s.Altitude - 1, MahDrawn = s.MahDrawn + 1 })
            .Build();

        FlightMetrics.ReturnCost(track).ShouldBeNull();
    }

    [Fact]
    public void Failsafe_Needs_Link_Loss_And_A_Failsafe_Rth()
    {
        var track = new TrackBuilder().Then(s => s with { RcLinkOk = false }).Build();

        FlightMetrics.Failsafe(track).ShouldBeNull();
    }
}
