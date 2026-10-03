namespace Atmaca.GroundStation.ParameterSets;

/// <summary>
/// Field names of a parameter set as used by the validator and the editor (property names of the values DTO),
/// so that a violated rule can highlight its input field (UC-23 exception 23.0.E1).
/// </summary>
public static class SafetyParameterFields
{
    public const string RadiusR = nameof(RadiusR);
    public const string AltitudeH = nameof(AltitudeH);
    public const string ReleaseMarginM = nameof(ReleaseMarginM);
    public const string FenceConfirmTime = nameof(FenceConfirmTime);
    public const string NominalCapacityC = nameof(NominalCapacityC);
    public const string LandingReservePercent = nameof(LandingReservePercent);
    public const string LandingAllowanceL = nameof(LandingAllowanceL);
    public const string ReturnCostK = nameof(ReturnCostK);
    public const string BatteryConfirmTime = nameof(BatteryConfirmTime);
    public const string WarningTime = nameof(WarningTime);
    public const string CriticalCellVoltage = nameof(CriticalCellVoltage);
    public const string RthAltitude = nameof(RthAltitude);
    public const string FenceReturnAltitude = nameof(FenceReturnAltitude);
    public const string TrackbackDistance = nameof(TrackbackDistance);
    public const string SlowdownAltitude = nameof(SlowdownAltitude);
    public const string LandingSpeedHigh = nameof(LandingSpeedHigh);
    public const string LandingSpeedLow = nameof(LandingSpeedLow);
    public const string FailsafeMinDistance = nameof(FailsafeMinDistance);
    public const string GlobalMaxAltitude = nameof(GlobalMaxAltitude);
    public const string EasyMaxSpeed = nameof(EasyMaxSpeed);
    public const string EasyMaxClimbRate = nameof(EasyMaxClimbRate);
}
