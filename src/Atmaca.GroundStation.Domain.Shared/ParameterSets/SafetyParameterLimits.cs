namespace Atmaca.GroundStation.ParameterSets;

/// <summary>
/// Allowed ranges of the safety parameters (UC-23 step 4 and 7), shown as hints in the editor. Ranges from
/// CLAUDE.md / RAD UC-23: R, H, m, fence confirmation time, r and the global maximum altitude (SHGM). The other
/// ranges stay inside the limits of the INAV settings they are mapped to (docs/inav-notes.md), narrowed to values
/// that make sense for a 1 kg multirotor. Lengths in metres, speeds in m/s, times in seconds.
/// </summary>
public static class SafetyParameterLimits
{
    public const double RadiusMin = 10, RadiusMax = 300;
    public const double FenceAltitudeMin = 5, FenceAltitudeMax = 120;

    /// <summary>NFR-R6: at least 5 m between the fence and the release boundary. The maximum is R/2.</summary>
    public const double ReleaseMarginMin = 5;

    public const double FenceConfirmMin = 0.5, FenceConfirmMax = 3;

    public const double CapacityMin = 500, CapacityMax = 10000;

    /// <summary>Landing reserve r in percent.</summary>
    public const double LandingReserveMin = 15, LandingReserveMax = 40;

    public const double LandingAllowanceMin = 0, LandingAllowanceMax = 1000;
    public const double ReturnCostMin = 0.05, ReturnCostMax = 5;
    public const double BatteryConfirmMin = 0.5, BatteryConfirmMax = 10;
    public const double WarningTimeMin = 0, WarningTimeMax = 30;
    public const double CriticalCellVoltageMin = 3.0, CriticalCellVoltageMax = 3.6;

    /// <summary>The maximum is the global maximum altitude of the set.</summary>
    public const double RthAltitudeMin = 5;

    /// <summary>The maximum is H − m for a guest set and the global maximum altitude otherwise.</summary>
    public const double FenceReturnAltitudeMin = 2;

    public const double TrackbackMin = 50, TrackbackMax = 2000;
    public const double SlowdownAltitudeMin = 0.5, SlowdownAltitudeMax = 10;
    public const double LandingSpeedHighMin = 1, LandingSpeedHighMax = 20;
    public const double LandingSpeedLowMin = 0.5, LandingSpeedLowMax = 5;
    public const double FailsafeMinDistanceMin = 0, FailsafeMinDistanceMax = 650;

    /// <summary>SHGM: unmanned aircraft of class HA0 may fly at most 120 m above ground (NFR-L2).</summary>
    public const double GlobalMaxAltitudeMin = 5, GlobalMaxAltitudeMax = 120;

    public const double EasyMaxSpeedMin = 1, EasyMaxSpeedMax = 20;
    public const double EasyMaxClimbRateMin = 0.5, EasyMaxClimbRateMax = 10;
}
