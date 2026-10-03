namespace Atmaca.GroundStation.Metrics;

/// <summary>
/// Stable keys of <c>PerformanceMetric.Name</c>. Never rename a key: stored metrics refer to it.
/// </summary>
public static class MetricNames
{
    public const string HoverDriftRms = "HoverDriftRms";
    public const string HoverDriftMax = "HoverDriftMax";
    public const string AltitudeHoldRms = "AltitudeHoldRms";
    public const string HoverSegmentDuration = "HoverSegmentDuration";
    public const string FenceResponse = "FenceResponse";
    public const string FenceOvershootHorizontal = "FenceOvershootHorizontal";
    public const string FenceOvershootVertical = "FenceOvershootVertical";
    public const string BatteryThresholdError = "BatteryThresholdError";
    public const string RemainingCapacity = "RemainingCapacity";
    public const string LandingError = "LandingError";
    public const string FailsafeResponse = "FailsafeResponse";
    public const string ReturnCost = "ReturnCost";
    public const string ReturnDistance = "ReturnDistance";
    public const string ReturnCharge = "ReturnCharge";
    public const string ChargeUsed = "ChargeUsed";
}
