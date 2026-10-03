using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities;

namespace Atmaca.GroundStation.Flights;

/// <summary>
/// A computed measure of a flight with value, unit, threshold and pass/fail (RAD Table 40).
/// <see cref="Name"/> is a key from <c>Metrics.MetricNames</c>.
/// </summary>
public class PerformanceMetric : Entity<Guid>
{
    public Guid FlightId { get; private set; }

    public string Name { get; private set; }

    public double Value { get; private set; }

    public string Unit { get; private set; }

    /// <summary>Threshold the value was evaluated against; null for informational metrics.</summary>
    public double? Threshold { get; private set; }

    /// <summary>Null when the metric has no threshold.</summary>
    public bool? Passed { get; private set; }

    protected PerformanceMetric()
    {
        Name = null!;
        Unit = null!;
    }

    internal PerformanceMetric(Guid id, Guid flightId, string name, double value, string unit,
        double? threshold, bool? passed)
        : base(id)
    {
        FlightId = flightId;
        Name = Check.NotNullOrWhiteSpace(name, nameof(name), PerformanceMetricConsts.MaxNameLength);
        Value = value;
        Unit = Check.NotNull(unit, nameof(unit), PerformanceMetricConsts.MaxUnitLength);
        Threshold = threshold;
        Passed = passed;
    }
}
