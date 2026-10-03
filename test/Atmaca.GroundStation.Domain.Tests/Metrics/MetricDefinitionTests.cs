using System.Linq;
using Shouldly;
using Xunit;

namespace Atmaca.GroundStation.Metrics;

public class MetricDefinitionTests
{
    [Theory]
    [InlineData(1.2, true)]
    [InlineData(1.5, true)]
    [InlineData(1.9, false)]
    public void Hover_Drift_Rms_Passes_Up_To_1_5_m(double value, bool expected)
    {
        var definition = MetricDefinitions.HoverDriftRms;
        definition.IsMet(value, definition.DefaultThreshold!.Value).ShouldBe(expected);
    }

    [Theory]
    [InlineData(13.1, true)]
    [InlineData(-50, true)]
    [InlineData(-50.1, false)]
    [InlineData(60, false)]
    public void Battery_Threshold_Error_Passes_Within_50_mAh(double value, bool expected)
    {
        var definition = MetricDefinitions.BatteryThresholdError;
        definition.IsMet(value, definition.DefaultThreshold!.Value).ShouldBe(expected);
    }

    [Theory]
    [InlineData(20.4, true)]
    [InlineData(19.9, false)]
    public void Remaining_Capacity_Passes_From_20_Percent(double value, bool expected)
    {
        var definition = MetricDefinitions.RemainingCapacity;
        definition.IsMet(value, definition.DefaultThreshold!.Value).ShouldBe(expected);
    }

    [Fact]
    public void Catalogue_Has_Unique_Names_And_Thresholds_Where_Compared()
    {
        MetricDefinitions.All.Select(d => d.Name).ShouldBeUnique();
        MetricDefinitions.All
            .Where(d => d.Comparison != ThresholdComparison.None)
            .ShouldAllBe(d => d.DefaultThreshold != null);
        MetricDefinitions.Find(MetricNames.LandingError).ShouldBe(MetricDefinitions.LandingError);
    }
}
