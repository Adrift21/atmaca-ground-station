namespace Atmaca.GroundStation.Metrics;

public enum ThresholdComparison
{
    /// <summary>Informational metric without a pass/fail threshold.</summary>
    None = 0,
    AtMost = 1,
    AtLeast = 2,
    /// <summary>|value| must not exceed the threshold (e.g. battery threshold error ±50 mAh).</summary>
    WithinPlusMinus = 3
}
