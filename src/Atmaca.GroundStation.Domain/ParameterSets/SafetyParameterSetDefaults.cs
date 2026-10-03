using Atmaca.GroundStation.Pilots;

namespace Atmaca.GroundStation.ParameterSets;

/// <summary>
/// Values of the "New set" form (UC-23 step 4): the defaults named in the RAD use cases (fence 50 m / 30 m / 15 m /
/// 1 s, landing reserve 20 %, warning 5 s, battery debounce 2 s, RTH at 30 m with 300 m trackback, slowdown at
/// 10 m with at most 1 m/s below it) and the 6S 3000 mAh battery of the air vehicle. Guest sets climb and descend
/// at most 1 m/s in Easy mode, so that a landing in place stays within the low landing speed; owner sets 2 m/s.
/// </summary>
public static class SafetyParameterSetDefaults
{
    public static FenceRule Fence(PilotType type) => type == PilotType.Guest
        ? new FenceRule(radiusR: 50, altitudeH: 30, releaseMarginM: 15, confirmTime: 1.0)
        : new FenceRule(radiusR: 300, altitudeH: 120, releaseMarginM: 20, confirmTime: 1.0);

    public static BatteryRthRule Battery() =>
        new(nominalCapacityC: 3000, landingReserveR: 0.20, landingAllowanceL: 150, returnCostK: 0.90,
            confirmTime: 2.0, warningTime: 5.0, criticalCellVoltage: 3.3);

    public static ReturnSettings Return(PilotType type) => type == PilotType.Guest
        ? new ReturnSettings(rthAltitude: 20, fenceReturnAltitude: 12, trackbackDistance: 300, slowdownAltitude: 10,
            landingSpeedHigh: 2.0, landingSpeedLow: 1.0, failsafeMinDistance: 5, globalMaxAltitude: 120,
            easyMaxSpeed: 5, easyMaxClimbRate: 1)
        : new ReturnSettings(rthAltitude: 30, fenceReturnAltitude: 30, trackbackDistance: 300, slowdownAltitude: 10,
            landingSpeedHigh: 2.0, landingSpeedLow: 1.0, failsafeMinDistance: 5, globalMaxAltitude: 120,
            easyMaxSpeed: 5, easyMaxClimbRate: 2);
}
