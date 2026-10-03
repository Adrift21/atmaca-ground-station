using System.Linq;
using Shouldly;
using Xunit;

namespace Atmaca.GroundStation.Analysis.Metrics;

/// <summary>
/// The C# port gives the same numbers as tools/metrics_ref.py itself, not only values within the truth tolerances.
/// Expected values were printed by the reference implementation for the synthetic flights.
/// </summary>
public class ReferenceImplementationTests
{
    private const double Exact = 1e-9;

    private static FlightTrack Load(string name) => new(SampleFiles.Read(name));

    [Theory]
    [InlineData("hover_before_tuning", 1.8985233216572717, 3.981356339126982)]
    [InlineData("hover_after_tuning", 1.20070793777769, 2.1640808702242573)]
    public void Hover_Drift(string name, double rms, double max)
    {
        var hover = FlightMetrics.HoverDrift(Load(name)).ShouldHaveSingleItem();

        hover.Start.ShouldBe(15.2, Exact);
        hover.End.ShouldBe(76.1, Exact);
        hover.Rms.ShouldBe(rms, Exact);
        hover.Max.ShouldBe(max, Exact);
        hover.AltitudeRms.ShouldBe(0.17894938210547762, Exact);
    }

    [Theory]
    [InlineData("guest_fence")]
    [InlineData("battery_rth")]
    [InlineData("failsafe_rth")]
    public void No_Hover_Segment_Without_20_Seconds_Of_Centred_Sticks_In_Easy(string name)
    {
        FlightMetrics.HoverDrift(Load(name)).ShouldBeEmpty();
    }

    [Fact]
    public void Fence()
    {
        var fence = FlightMetrics.Fence(Load("guest_fence"), 50.0, 1.0, 30.0);

        fence.ShouldNotBeNull();
        fence.FirstExceed.ShouldBe(17.8, Exact);
        fence.Confirmed.ShouldBe(18.8, Exact);
        fence.RthStart.ShouldBe(19.6);
        fence.Response.ShouldNotBeNull().ShouldBe(0.8, Exact);
        fence.OvershootHorizontal.ShouldBe(10.69777758625792, Exact);
        fence.Release.ShouldBe(28.1);
        fence.OvershootVertical.ShouldBe(0.0);
    }

    [Fact]
    public void Fence_Without_Fence_Rth_Measures_The_Episode_To_The_End_Of_The_Log()
    {
        var fence = FlightMetrics.Fence(Load("battery_rth"), 50.0, 1.0, 30.0);

        fence.ShouldNotBeNull();
        fence.FirstExceed.ShouldBe(15.6, Exact);
        fence.RthStart.ShouldBeNull();
        fence.Response.ShouldBeNull();
        fence.Release.ShouldBeNull();
        fence.OvershootHorizontal.ShouldBe(276.61374441269567, Exact);
    }

    [Fact]
    public void Fence_Is_Null_When_The_Drone_Stays_Inside()
    {
        FlightMetrics.Fence(Load("hover_after_tuning"), 50.0).ShouldBeNull();
    }

    [Fact]
    public void Battery_Rth()
    {
        var battery = FlightMetrics.BatteryRth(Load("battery_rth"), 3000, 0.2, 150, 0.9, 5.0);

        battery.ShouldNotBeNull();
        battery.RthStart.ShouldBe(306.7, Exact);
        battery.TriggerTime.ShouldBe(301.7, Exact);
        battery.TriggerMah.ShouldBe(1974.8, Exact);
        battery.ThresholdMah.ShouldBe(1961.0043106028418, Exact);
        battery.ThresholdError.ShouldBe(13.795689397158185, Exact);
        battery.RemainingMah.ShouldBe(613.0999999999999, Exact);
        battery.LandingError.ShouldBe(2.0017755103228247, Exact);
    }

    [Theory]
    [InlineData("hover_after_tuning")]
    [InlineData("guest_fence")]
    [InlineData("failsafe_rth")]
    public void Battery_Rth_Is_Null_Without_A_Battery_Rth(string name)
    {
        FlightMetrics.BatteryRth(Load(name), 3000, 0.2, 150, 0.9).ShouldBeNull();
    }

    [Theory]
    [InlineData("hover_after_tuning", 0.0)]
    [InlineData("guest_fence", 13.00130936670711)]
    [InlineData("battery_rth", 2.0017755103228247)]
    [InlineData("failsafe_rth", 0.9975409112049254)]
    public void Landing_Error(string name, double expected)
    {
        FlightMetrics.LandingError(Load(name)).ShouldBe(expected, Exact);
    }

    [Theory]
    [InlineData("battery_rth", 0.9011413003709046)]
    [InlineData("failsafe_rth", null)] // the pilot takes over before the descent
    [InlineData("guest_fence", null)] // released before the descent
    [InlineData("hover_after_tuning", null)] // no RTH
    public void Return_Cost(string name, double? expected)
    {
        var k = FlightMetrics.ReturnCost(Load(name));

        if (expected == null)
        {
            k.ShouldBeNull();
        }
        else
        {
            k.ShouldNotBeNull().ShouldBe(expected.Value, Exact);
        }
    }

    [Fact]
    public void Failsafe()
    {
        var failsafe = FlightMetrics.Failsafe(Load("failsafe_rth"));

        failsafe.ShouldNotBeNull();
        failsafe.LinkLost.ShouldBe(35.1, Exact);
        failsafe.RthStart.ShouldBe(35.6, Exact);
        failsafe.Response.ShouldBe(0.5, Exact);
        failsafe.LinkRestored.ShouldBe(57.1);
        failsafe.ControlRegained.ShouldBe(57.9);
    }

    [Fact]
    public void Estimate_Return_Cost_Needs_Three_Flights()
    {
        var flights = new[] { "battery_rth", "failsafe_rth", "guest_fence" }.Select(n => FlightMetrics.ReturnCost(Load(n)));

        FlightMetrics.EstimateReturnCost(flights).ShouldBe((null, 1));
    }
}
