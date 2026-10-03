using System.Collections.Generic;
using System.Linq;

namespace Atmaca.GroundStation.Metrics;

/// <summary>
/// Catalogue of the flight metrics and their success-criteria thresholds (CLAUDE.md "Metrics", RAD NFR-P1…P4).
/// </summary>
public static class MetricDefinitions
{
    public static readonly MetricDefinition HoverDriftRms =
        new(MetricNames.HoverDriftRms, "SC-2", "m", ThresholdComparison.AtMost, 1.5);

    public static readonly MetricDefinition HoverDriftMax =
        new(MetricNames.HoverDriftMax, "SC-2", "m", ThresholdComparison.AtMost, 3.0);

    public static readonly MetricDefinition AltitudeHoldRms =
        new(MetricNames.AltitudeHoldRms, "SC-2", "m", ThresholdComparison.AtMost, 1.0);

    public static readonly MetricDefinition HoverSegmentDuration =
        new(MetricNames.HoverSegmentDuration, "SC-2", "s", ThresholdComparison.None, null);

    public static readonly MetricDefinition FenceResponse =
        new(MetricNames.FenceResponse, "SC-6", "s", ThresholdComparison.AtMost, 1.0);

    public static readonly MetricDefinition FenceOvershootHorizontal =
        new(MetricNames.FenceOvershootHorizontal, "SC-6", "m", ThresholdComparison.AtMost, 15.0);

    public static readonly MetricDefinition FenceOvershootVertical =
        new(MetricNames.FenceOvershootVertical, "SC-6", "m", ThresholdComparison.AtMost, 5.0);

    public static readonly MetricDefinition BatteryThresholdError =
        new(MetricNames.BatteryThresholdError, "SC-5", "mAh", ThresholdComparison.WithinPlusMinus, 50.0);

    public static readonly MetricDefinition RemainingCapacity =
        new(MetricNames.RemainingCapacity, "SC-5", "%", ThresholdComparison.AtLeast, 20.0);

    public static readonly MetricDefinition LandingError =
        new(MetricNames.LandingError, "SC-3", "m", ThresholdComparison.AtMost, 3.0);

    public static readonly MetricDefinition FailsafeResponse =
        new(MetricNames.FailsafeResponse, "SC-4", "s", ThresholdComparison.AtMost, 2.0);

    public static readonly MetricDefinition ReturnCost =
        new(MetricNames.ReturnCost, null, "mAh/m", ThresholdComparison.None, null);

    /// <summary>Horizontal distance of the RTH return leg that <see cref="ReturnCost"/> is computed from.</summary>
    public static readonly MetricDefinition ReturnDistance =
        new(MetricNames.ReturnDistance, null, "m", ThresholdComparison.None, null);

    /// <summary>Charge used on the RTH return leg that <see cref="ReturnCost"/> is computed from.</summary>
    public static readonly MetricDefinition ReturnCharge =
        new(MetricNames.ReturnCharge, null, "mAh", ThresholdComparison.None, null);

    public static readonly MetricDefinition ChargeUsed =
        new(MetricNames.ChargeUsed, null, "mAh", ThresholdComparison.None, null);

    public static IReadOnlyList<MetricDefinition> All { get; } =
    [
        HoverDriftRms, HoverDriftMax, AltitudeHoldRms, HoverSegmentDuration,
        FenceResponse, FenceOvershootHorizontal, FenceOvershootVertical,
        BatteryThresholdError, RemainingCapacity, LandingError, FailsafeResponse,
        ReturnCost, ReturnDistance, ReturnCharge, ChargeUsed
    ];

    public static MetricDefinition? Find(string name)
    {
        return All.FirstOrDefault(d => d.Name == name);
    }
}
