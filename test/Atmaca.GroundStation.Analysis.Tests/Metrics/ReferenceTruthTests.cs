using System;
using System.Text.Json;
using Shouldly;
using Xunit;

namespace Atmaca.GroundStation.Analysis.Metrics;

/// <summary>
/// Port of tools/check_truth.py: the metrics of the synthetic flights must reproduce the ground truth of
/// samples/*.truth.json within the same tolerances.
/// </summary>
public class ReferenceTruthTests
{
    private const double TTime = 0.15, TDist = 0.15, TMah = 3.0;

    private static FlightTrack Load(string name) => new(SampleFiles.Read(name));

    private static double Want(JsonElement truth, string property) => truth.GetProperty(property).GetDouble();

    private static void Check(string name, double? got, double want, double tolerance)
    {
        got.ShouldNotBeNull(name);
        Math.Abs(got.Value - want).ShouldBeLessThanOrEqualTo(tolerance, $"{name}: got {got:0.###}, want {want}");
    }

    [Theory]
    [InlineData("hover_before_tuning")]
    [InlineData("hover_after_tuning")]
    public void Hover_Drift(string name)
    {
        var truth = SampleFiles.Truth(name);
        var hover = FlightMetrics.HoverDrift(Load(name));

        hover.Count.ShouldBe(1, "segments found");
        Check("drift RMS [m]", hover[0].Rms, Want(truth, "hover_drift_rms_m"), 0.05);
        Check("drift max [m]", hover[0].Max, Want(truth, "hover_drift_max_m"), 0.05);
        Check("altitude RMS [m]", hover[0].AltitudeRms, Want(truth, "alt_hold_rms_m"), 0.05);
    }

    [Fact]
    public void Guest_Fence()
    {
        var truth = SampleFiles.Truth("guest_fence");
        var fence = FlightMetrics.Fence(Load("guest_fence"), radius: 50.0, confirm: 1.0, altitude: 30.0);

        fence.ShouldNotBeNull();
        Check("response [s]", fence.Response, Want(truth, "fence_response_s"), TTime);
        Check("overshoot horizontal [m]", fence.OvershootHorizontal, Want(truth, "fence_overshoot_h_m"), TDist);
        Check("overshoot vertical [m]", fence.OvershootVertical, Want(truth, "fence_overshoot_v_m"), TDist);
        Check("release [s]", fence.Release, Want(truth, "release_s"), TTime);
    }

    [Fact]
    public void Battery_Rth()
    {
        var truth = SampleFiles.Truth("battery_rth");
        var track = Load("battery_rth");
        var battery = FlightMetrics.BatteryRth(track, capacity: 3000, landingReserve: 0.2, landingAllowance: 150,
            returnCost: 0.9, warning: 5.0);

        battery.ShouldNotBeNull();
        Check("RTH start [s]", battery.RthStart, Want(truth, "rth_start_s"), TTime);
        Check("threshold error [mAh]", battery.ThresholdError, Want(truth, "battery_threshold_error_mah"), TMah);
        Check("remaining [mAh]", battery.RemainingMah, Want(truth, "remaining_mah"), TMah);
        Check("landing error [m]", battery.LandingError, Want(truth, "landing_error_m"), TDist);
        Check("return cost k [mAh/m]", FlightMetrics.ReturnCost(track), Want(truth, "k_estimate_mAh_per_m"), 0.02);
    }

    [Fact]
    public void Failsafe_Rth()
    {
        var truth = SampleFiles.Truth("failsafe_rth");
        var failsafe = FlightMetrics.Failsafe(Load("failsafe_rth"));

        failsafe.ShouldNotBeNull();
        Check("response [s]", failsafe.Response, Want(truth, "failsafe_response_s"), TTime);
        Check("link restored [s]", failsafe.LinkRestored, Want(truth, "link_restored_s"), TTime);
        Check("control regained [s]", failsafe.ControlRegained, Want(truth, "control_regained_s"), 0.25);
    }
}
