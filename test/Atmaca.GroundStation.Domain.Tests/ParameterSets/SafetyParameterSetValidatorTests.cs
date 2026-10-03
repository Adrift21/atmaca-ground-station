using System;
using System.Linq;
using Atmaca.GroundStation.Pilots;
using Shouldly;
using Xunit;

namespace Atmaca.GroundStation.ParameterSets;

public class SafetyParameterSetValidatorTests
{
    private static ParameterViolation[] Validate(SafetyParameterSet set) =>
        SafetyParameterSetValidator.Validate(set.Type, set.FenceRule, set.BatteryRthRule, set.ReturnSettings).ToArray();

    private static ParameterViolation[] Validate(PilotType type, FenceRule fence, BatteryRthRule? battery = null,
        ReturnSettings? settings = null) =>
        SafetyParameterSetValidator.Validate(type, fence, battery ?? DemoSets.Battery(0.9),
            settings ?? DemoSets.GuestReturn(20, 12, 5)).ToArray();

    [Fact]
    public void The_Demo_Sets_Are_Valid()
    {
        Validate(DemoSets.OwnerField()).ShouldBeEmpty();
        Validate(DemoSets.GuestPark()).ShouldBeEmpty();
        Validate(DemoSets.GuestPicnic()).ShouldBeEmpty();
    }

    [Fact]
    public void SCN_07_Fence_Return_Above_The_Release_Altitude_Of_A_Guest_Set()
    {
        var violations = Validate(PilotType.Guest, new FenceRule(40, 20, 10, 1.0), DemoSets.Battery(0.88),
            DemoSets.GuestReturn(15, 30, 4));

        violations.ShouldBe([
            new ParameterViolation(SafetyParameterFields.FenceReturnAltitude,
                "Fence-return altitude (30 m) must be lower than H − m (20 − 10 = 10 m) for a guest set.")
        ]);
    }

    [Fact]
    public void Owner_Fence_Return_Is_Not_Bound_To_The_Release_Altitude()
    {
        Validate(PilotType.Owner, new FenceRule(40, 20, 10, 1.0), settings: DemoSets.OwnerReturn()).ShouldBeEmpty();
    }

    [Theory]
    [InlineData(5, 30, 2, SafetyParameterFields.RadiusR, "Fence radius R (5 m) must be between 10 and 300 m.")]
    [InlineData(301, 30, 15, SafetyParameterFields.RadiusR, "Fence radius R (301 m) must be between 10 and 300 m.")]
    [InlineData(50, 4, 2, SafetyParameterFields.AltitudeH, "Fence altitude H (4 m) must be between 5 and 120 m (SHGM limit).")]
    [InlineData(50, 30, 4, SafetyParameterFields.ReleaseMarginM, "Release margin m (4 m) must be between 5 m and R/2 (50 / 2 = 25 m).")]
    [InlineData(50, 30, 26, SafetyParameterFields.ReleaseMarginM, "Release margin m (26 m) must be between 5 m and R/2 (50 / 2 = 25 m).")]
    public void Fence_Ranges(double radius, double altitude, double margin, string field, string message)
    {
        // A low fence-return altitude keeps the guest rule satisfied, so only the range is reported.
        var violations = Validate(PilotType.Guest, new FenceRule(radius, altitude, margin, 1.0),
            settings: DemoSets.GuestReturn(5, 2, 5));

        violations.ShouldContain(new ParameterViolation(field, message));
    }

    [Theory]
    [InlineData(0.4)]
    [InlineData(3.5)]
    public void Fence_Confirmation_Time_Range(double confirm)
    {
        Validate(PilotType.Guest, new FenceRule(50, 30, 15, confirm)).ShouldHaveSingleItem().Message
            .ShouldBe($"Fence confirmation time ({confirm.ToString(System.Globalization.CultureInfo.InvariantCulture)} s) must be between 0.5 and 3 s.");
    }

    [Fact]
    public void Landing_Reserve_Is_Checked_In_Percent()
    {
        var battery = new BatteryRthRule(3000, 0.10, 150, 0.9, 2.0, 5.0, 3.3);

        Validate(PilotType.Guest, new FenceRule(50, 30, 15, 1.0), battery).ShouldHaveSingleItem()
            .ShouldBe(new ParameterViolation(SafetyParameterFields.LandingReservePercent,
                "Landing reserve r (10 %) must be between 15 and 40 %."));
    }

    [Fact]
    public void Landing_Allowance_Must_Leave_Usable_Charge()
    {
        var battery = new BatteryRthRule(1000, 0.40, 800, 0.9, 2.0, 5.0, 3.3);

        Validate(PilotType.Guest, new FenceRule(50, 30, 15, 1.0), battery).ShouldContain(v =>
            v.Field == SafetyParameterFields.LandingAllowanceL &&
            v.Message.StartsWith("Landing allowance L (800 mAh) must be smaller than C · (1 − r) (1000 · 0.6 = 600 mAh)"));
    }

    [Fact]
    public void Rth_Altitude_And_Fence_Altitude_Stay_Below_The_Global_Maximum()
    {
        var settings = new ReturnSettings(80, 12, 300, 10, 2.0, 1.0, 5, 60, 5, 1);

        Validate(PilotType.Guest, new FenceRule(50, 70, 15, 1.0), settings: settings).ShouldBe([
            new ParameterViolation(SafetyParameterFields.RthAltitude,
                "RTH altitude (80 m) must not exceed the global max. altitude (60 m)."),
            new ParameterViolation(SafetyParameterFields.AltitudeH,
                "Fence altitude H (70 m) must not exceed the global max. altitude (60 m).")
        ], ignoreOrder: true);
    }

    [Fact]
    public void Global_Maximum_Altitude_Follows_SHGM()
    {
        var settings = new ReturnSettings(30, 12, 300, 10, 2.0, 1.0, 5, 150, 5, 2);

        Validate(PilotType.Guest, new FenceRule(50, 30, 15, 1.0), settings: settings).ShouldContain(
            new ParameterViolation(SafetyParameterFields.GlobalMaxAltitude,
                "Global max. altitude (150 m) must be between 5 and 120 m (SHGM)."));
    }

    [Fact]
    public void Landing_Speeds()
    {
        var settings = new ReturnSettings(30, 12, 300, 10, 1.5, 2.0, 5, 120, 5, 2);

        Validate(PilotType.Guest, new FenceRule(50, 30, 15, 1.0), settings: settings).ShouldBe([
            new ParameterViolation(SafetyParameterFields.LandingSpeedLow,
                "Landing speed low (2 m/s) must not exceed the landing speed high (1.5 m/s).")
        ]);
    }

    [Fact]
    public void Guest_Easy_Climb_Rate_Must_Not_Exceed_The_Low_Landing_Speed()
    {
        // A landing in place descends at the Easy climb rate down to the ground (A2): 1 m/s for guests by default.
        SafetyParameterSetDefaults.Return(PilotType.Guest).EasyMaxClimbRate.ShouldBe(1);
        SafetyParameterSetDefaults.Return(PilotType.Owner).EasyMaxClimbRate.ShouldBe(2);

        var fast = new ReturnSettings(20, 12, 300, 10, 2.0, 1.0, 5, 120, 5, 2);
        Validate(PilotType.Guest, new FenceRule(50, 30, 15, 1.0), settings: fast).ShouldBe([
            new ParameterViolation(SafetyParameterFields.EasyMaxClimbRate,
                "Easy max. climb rate (2 m/s) must not exceed the landing speed low (1 m/s) for a guest set: a landing " +
                "in place descends at the Easy climb rate down to the ground.")
        ]);
        Validate(PilotType.Owner, new FenceRule(50, 30, 15, 1.0), settings: fast).ShouldBeEmpty("owner sets may climb at 2 m/s");
    }

    [Fact]
    public void Every_Field_Reports_Its_Own_Range()
    {
        var settings = new ReturnSettings(30, 1, 20, 20, 30, 10, 700, 120, 30, 20);
        var battery = new BatteryRthRule(100, 0.20, -1, 9, 20, 40, 4.0);

        var fields = Validate(PilotType.Owner, new FenceRule(50, 30, 15, 1.0), battery, settings).Select(v => v.Field);

        fields.ShouldBe([
            SafetyParameterFields.NominalCapacityC, SafetyParameterFields.LandingAllowanceL,
            SafetyParameterFields.ReturnCostK, SafetyParameterFields.BatteryConfirmTime, SafetyParameterFields.WarningTime,
            SafetyParameterFields.CriticalCellVoltage, SafetyParameterFields.FenceReturnAltitude,
            SafetyParameterFields.TrackbackDistance, SafetyParameterFields.SlowdownAltitude,
            SafetyParameterFields.LandingSpeedHigh, SafetyParameterFields.LandingSpeedLow,
            SafetyParameterFields.FailsafeMinDistance, SafetyParameterFields.EasyMaxSpeed,
            SafetyParameterFields.EasyMaxClimbRate
        ], ignoreOrder: true);
    }

    [Fact]
    public void Not_A_Number_Is_Out_Of_Range()
    {
        Validate(PilotType.Guest, new FenceRule(double.NaN, 30, 15, 1.0))
            .ShouldContain(v => v.Field == SafetyParameterFields.RadiusR);
    }

    [Fact]
    public void Ensure_Valid_Throws_With_The_Violations()
    {
        var exception = Should.Throw<SafetyParameterSetInvalidException>(() => SafetyParameterSetManager.EnsureValid(
            PilotType.Guest, new FenceRule(40, 20, 10, 1.0), DemoSets.Battery(0.88), DemoSets.GuestReturn(15, 30, 4)));

        exception.Code.ShouldBe(GroundStationDomainErrorCodes.ParameterSetInvalid);
        exception.Violations.ShouldHaveSingleItem().Field.ShouldBe(SafetyParameterFields.FenceReturnAltitude);
        exception.Data["Count"].ShouldBe(1);
        exception.Data["Violations"]!.ToString()!.ShouldStartWith("Fence-return altitude (30 m)");
    }
}
