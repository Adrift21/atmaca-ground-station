using System.Collections.Generic;
using Volo.Abp.Domain.Values;

namespace Atmaca.GroundStation.ParameterSets;

/// <summary>
/// Distance-dependent battery return: T(d) = C·(1 − r) − L − k·d (RAD Figure 5, UC-11).
/// </summary>
public class BatteryRthRule : ValueObject
{
    /// <summary>Nominal capacity C in mAh.</summary>
    public double NominalCapacityC { get; private set; }

    /// <summary>Landing reserve r as a fraction of C (0.20 = 20 %).</summary>
    public double LandingReserveR { get; private set; }

    /// <summary>Landing allowance L in mAh (charge for descent and landing).</summary>
    public double LandingAllowanceL { get; private set; }

    /// <summary>Return cost k in mAh per metre of horizontal distance.</summary>
    public double ReturnCostK { get; private set; }

    /// <summary>Debounce time in seconds before the threshold counts as crossed (NFR-R6).</summary>
    public double ConfirmTime { get; private set; }

    /// <summary>Warning period in seconds between trigger and RTH start.</summary>
    public double WarningTime { get; private set; }

    /// <summary>Cell voltage in V that forces a landing.</summary>
    public double CriticalCellVoltage { get; private set; }

    private BatteryRthRule()
    {
    }

    public BatteryRthRule(
        double nominalCapacityC,
        double landingReserveR,
        double landingAllowanceL,
        double returnCostK,
        double confirmTime,
        double warningTime,
        double criticalCellVoltage)
    {
        NominalCapacityC = nominalCapacityC;
        LandingReserveR = landingReserveR;
        LandingAllowanceL = landingAllowanceL;
        ReturnCostK = returnCostK;
        ConfirmTime = confirmTime;
        WarningTime = warningTime;
        CriticalCellVoltage = criticalCellVoltage;
    }

    /// <summary>Consumed charge in mAh at which the return must start, at distance d metres from home.</summary>
    public double Threshold(double distance)
    {
        return NominalCapacityC * (1 - LandingReserveR) - LandingAllowanceL - ReturnCostK * distance;
    }

    /// <summary>
    /// EF Core tracks an owned value object as part of exactly one owner, so an instance must never be
    /// shared between two entities (e.g. two versions of a set). Owners store a copy.
    /// </summary>
    internal BatteryRthRule Copy() => (BatteryRthRule)MemberwiseClone();

    protected override IEnumerable<object> GetAtomicValues()
    {
        yield return NominalCapacityC;
        yield return LandingReserveR;
        yield return LandingAllowanceL;
        yield return ReturnCostK;
        yield return ConfirmTime;
        yield return WarningTime;
        yield return CriticalCellVoltage;
    }
}
