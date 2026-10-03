using System;
using Atmaca.GroundStation.Pilots;
using Shouldly;
using Xunit;

namespace Atmaca.GroundStation.ParameterSets;

public class SafetyParameterSetTests
{
    private static readonly ReturnSettings Return = new(20, 12, 300, 10, 2.0, 1.0, 5, 120, 5, 2);

    private static BatteryRthRule Battery(double k = 0.9) => new(3000, 0.20, 150, k, 2.0, 5.0, 3.3);

    [Fact]
    public void Battery_Threshold_Matches_Scenario_SCN_03()
    {
        // SCN-03: T(320 m) = 3000 · 0.8 − 150 − 0.9 · 320 = 1962 mAh
        Battery().Threshold(320).ShouldBe(1962, tolerance: 1e-9);
    }

    [Fact]
    public void Release_Radius_Is_R_Minus_M()
    {
        new FenceRule(50, 30, 15, 1.0).ReleaseRadius.ShouldBe(35);
    }

    [Fact]
    public void New_Set_Starts_At_Version_1()
    {
        var set = new SafetyParameterSet(Guid.NewGuid(), "Guest – Park", PilotType.Guest,
            new FenceRule(40, 30, 15, 1.0), Battery(), Return);

        set.Version.ShouldBe(1);
        set.PreviousVersionId.ShouldBeNull();
    }

    [Fact]
    public void Edit_Creates_Next_Version_And_Keeps_The_Old_One()
    {
        var v1 = new SafetyParameterSet(Guid.NewGuid(), "Guest – Park", PilotType.Guest,
            new FenceRule(40, 30, 15, 1.0), Battery(), Return);

        var v2 = v1.CreateNextVersion(Guid.NewGuid(), new FenceRule(50, 30, 15, 1.0), Battery(), Return);

        v2.Version.ShouldBe(2);
        v2.PreviousVersionId.ShouldBe(v1.Id);
        v2.Name.ShouldBe(v1.Name);
        v2.Type.ShouldBe(v1.Type);
        v2.FenceRule.RadiusR.ShouldBe(50);
        v1.FenceRule.RadiusR.ShouldBe(40);
    }

    [Fact]
    public void Copy_Starts_A_New_Set_With_The_Same_Values()
    {
        var park = new SafetyParameterSet(Guid.NewGuid(), "Guest – Park", PilotType.Guest,
            new FenceRule(50, 30, 15, 1.0), Battery(), Return);

        var picnic = park.CopyAs(Guid.NewGuid(), "Guest – Picnic");

        picnic.Name.ShouldBe("Guest – Picnic");
        picnic.Version.ShouldBe(1);
        picnic.PreviousVersionId.ShouldBeNull();
        picnic.FenceRule.ValueEquals(park.FenceRule).ShouldBeTrue();
        picnic.BatteryRthRule.ValueEquals(park.BatteryRthRule).ShouldBeTrue();
    }

    [Fact]
    public void Value_Objects_Compare_By_Value()
    {
        Battery(0.88).ValueEquals(Battery(0.88)).ShouldBeTrue();
        Battery(0.88).ValueEquals(Battery(0.9)).ShouldBeFalse();
    }

    [Fact]
    public void Versions_Never_Share_Value_Object_Instances()
    {
        // EF Core cannot store one owned instance for two owners (the second row would get NULL columns).
        var fence = new FenceRule(50, 30, 15, 1.0);
        var v1 = new SafetyParameterSet(Guid.NewGuid(), "Guest – Park", PilotType.Guest, fence, Battery(), Return);
        var v2 = v1.CreateNextVersion(Guid.NewGuid(), v1.FenceRule, Battery(0.88), v1.ReturnSettings);

        v2.FenceRule.ShouldNotBeSameAs(v1.FenceRule);
        v2.ReturnSettings.ShouldNotBeSameAs(v1.ReturnSettings);
        v1.FenceRule.ShouldNotBeSameAs(fence);
        v2.FenceRule.ValueEquals(v1.FenceRule).ShouldBeTrue();
    }
}
