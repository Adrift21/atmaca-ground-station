using Shouldly;
using Xunit;

namespace Atmaca.GroundStation.Analysis.Flights;

public class FlightSummaryCalculatorTests
{
    private static FlightSummary Summarise(string name)
    {
        var samples = SampleFiles.Read(name);
        return FlightSummaryCalculator.Calculate(samples, new FlightSegment(0, samples.Count));
    }

    [Fact]
    public void Fence_Flight_Reaches_R_Plus_The_Overshoot()
    {
        var truth = SampleFiles.Truth("guest_fence");
        var summary = Summarise("guest_fence");

        var expected = truth.GetProperty("R_m").GetDouble() + truth.GetProperty("fence_overshoot_h_m").GetDouble();
        summary.MaxDistance.ShouldBe(expected, tolerance: 0.15);
        summary.HomeLatitude.ShouldBe(41.17);
        summary.HomeLongitude.ShouldBe(29.6);
    }

    [Fact]
    public void Battery_Flight_Uses_The_Charge_Until_Touchdown()
    {
        var truth = SampleFiles.Truth("battery_rth");
        var samples = SampleFiles.Read("battery_rth");
        var summary = FlightSummaryCalculator.Calculate(samples, new FlightSegment(0, samples.Count));

        // remaining = C − charge at the end of the log (truth) ⇒ consumed = C − remaining − charge at arming
        var expectedConsumed = truth.GetProperty("C_mAh").GetDouble() - truth.GetProperty("remaining_mah").GetDouble()
                               - samples[0].MahDrawn;
        summary.ConsumedMah.ShouldBe(expectedConsumed, tolerance: 3.0);
        summary.MaxDistance.ShouldBeGreaterThanOrEqualTo(truth.GetProperty("rth_start_distance_m").GetDouble() - 0.15);
        summary.MaxDistance.ShouldBeLessThan(330);
        summary.MaxAltitude.ShouldBe(30, tolerance: 0.01);
    }

    [Fact]
    public void Duration_Runs_From_Arming_To_The_Last_Sample()
    {
        var samples = SampleFiles.Read("hover_after_tuning");
        var summary = Summarise("hover_after_tuning");

        summary.StartTime.ShouldBe(samples[0].Time);
        summary.EndTime.ShouldBe(samples[^1].Time);
        summary.Duration.TotalSeconds.ShouldBe(samples[^1].Time - samples[0].Time, tolerance: 1e-9);
    }
}
