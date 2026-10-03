using System;

namespace Atmaca.GroundStation.Metrics;

/// <param name="Name">Key from <see cref="MetricNames"/>.</param>
/// <param name="Criterion">Success criterion the metric belongs to (e.g. "SC-2"), or null.</param>
/// <param name="Unit">SI unit shown in the UI and in CSV exports.</param>
/// <param name="Comparison">How the value is compared with the threshold.</param>
/// <param name="DefaultThreshold">Threshold from the success criteria; null for informational metrics.</param>
public sealed record MetricDefinition(
    string Name,
    string? Criterion,
    string Unit,
    ThresholdComparison Comparison,
    double? DefaultThreshold)
{
    public bool IsMet(double value, double threshold)
    {
        return Comparison switch
        {
            ThresholdComparison.AtMost => value <= threshold,
            ThresholdComparison.AtLeast => value >= threshold,
            ThresholdComparison.WithinPlusMinus => Math.Abs(value) <= threshold,
            _ => true
        };
    }
}
