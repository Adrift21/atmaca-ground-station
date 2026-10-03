using System;
using Atmaca.GroundStation.Pilots;
using Volo.Abp;

namespace Atmaca.GroundStation.ParameterSets;

/// <summary>The sets of the demo data (GroundStationDemoDataSeeder, SCN-01/03/07) with fixed ids and times.</summary>
public static class DemoSets
{
    public static BatteryRthRule Battery(double returnCostK) => new(3000, 0.20, 150, returnCostK, 2.0, 5.0, 3.3);

    public static ReturnSettings OwnerReturn(double rthAltitude = 30) =>
        new(rthAltitude, 30, 300, 10, 2.0, 1.0, 5, 120, 5, 2);

    public static ReturnSettings GuestReturn(double rthAltitude, double fenceReturnAltitude, double easyMaxSpeed) =>
        new(rthAltitude, fenceReturnAltitude, 300, 10, 2.0, 1.0, 5, 120, easyMaxSpeed, 2);

    /// <summary>Owner – Field v4 (22 Nov 2026).</summary>
    public static SafetyParameterSet OwnerField() =>
        Dated(new SafetyParameterSet(new Guid("00000000-0000-0000-0000-000000000004"), "Owner – Field", PilotType.Owner,
            new FenceRule(300, 120, 20, 1.0), Battery(0.90), OwnerReturn()), version: 4, new DateTime(2026, 11, 22, 6, 30, 0));

    /// <summary>Guest – Park v2 (26 Nov 2026).</summary>
    public static SafetyParameterSet GuestPark() =>
        Dated(new SafetyParameterSet(new Guid("00000000-0000-0000-0000-000000000022"), "Guest – Park", PilotType.Guest,
            new FenceRule(50, 30, 15, 1.0), Battery(0.90), GuestReturn(20, 12, 5)), version: 2, new DateTime(2026, 11, 26, 16, 45, 0));

    /// <summary>Guest – Picnic v1 of SCN-07 (28 Nov 2026).</summary>
    public static SafetyParameterSet GuestPicnic() =>
        Dated(new SafetyParameterSet(new Guid("00000000-0000-0000-0000-000000000031"), "Guest – Picnic", PilotType.Guest,
            new FenceRule(40, 20, 10, 1.0), Battery(0.88), GuestReturn(15, 8, 4)), version: 1, new DateTime(2026, 11, 28, 18, 10, 0));

    private static SafetyParameterSet Dated(SafetyParameterSet set, int version, DateTime creationTime)
    {
        ObjectHelper.TrySetProperty(set, s => s.Version, () => version);
        ObjectHelper.TrySetProperty(set, s => s.CreationTime, () => DateTime.SpecifyKind(creationTime, DateTimeKind.Utc));
        return set;
    }
}
