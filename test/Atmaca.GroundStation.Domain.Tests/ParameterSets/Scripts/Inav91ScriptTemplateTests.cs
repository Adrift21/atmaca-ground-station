using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using Atmaca.GroundStation.Pilots;
using Shouldly;
using Volo.Abp;
using Xunit;

namespace Atmaca.GroundStation.ParameterSets.Scripts;

/// <summary>
/// The INAV 9.1 template: golden files (NFR-S2), determinism (NFR-R9), the limits of the INAV 9.1 CLI and
/// settings, and the behaviour of the logic conditions in the fence and battery scenarios of UC-11 to UC-13.
/// </summary>
public class Inav91ScriptTemplateTests
{
    private const string Firmware = "9.1.0";

    private static readonly ConfigurationScriptGenerator Generator = new([new Inav91ScriptTemplate()]);

    private static GeneratedScript Generate(SafetyParameterSet set, int firstSlot) =>
        Generator.Generate(set, "kaan", Firmware, firstSlot);

    // ---------------------------------------------------------------- golden files

    [Theory]
    [InlineData("guest-picnic-v1-slot10.txt", "picnic", 10)]
    [InlineData("guest-park-v2-slot0.txt", "park", 0)]
    [InlineData("owner-field-v4-slot20.txt", "owner", 20)]
    public void Matches_The_Golden_File(string fileName, string set, int firstSlot)
    {
        var text = Generate(Set(set), firstSlot).Text;

        var path = GoldenPath(fileName);
        if (!File.Exists(path) || Environment.GetEnvironmentVariable("ATMACA_UPDATE_GOLDEN") == "1")
        {
            File.WriteAllText(path, text);
            throw new InvalidOperationException($"Golden file written: {path}. Review it, then run the test again.");
        }

        text.ShouldBe(File.ReadAllText(path).Replace("\r\n", "\n"));
    }

    private static SafetyParameterSet Set(string name) => name switch
    {
        "picnic" => DemoSets.GuestPicnic(),
        "park" => DemoSets.GuestPark(),
        _ => DemoSets.OwnerField()
    };

    private static string GoldenPath(string fileName, [CallerFilePath] string sourceFile = "") =>
        Path.Combine(Path.GetDirectoryName(sourceFile)!, "Golden", "inav-9.1", fileName);

    // ---------------------------------------------------------------- determinism and header

    [Fact]
    public void Same_Version_Firmware_And_Slot_Give_Byte_Identical_Scripts()
    {
        var first = Generate(DemoSets.GuestPicnic(), 10);
        var culture = CultureInfo.CurrentCulture;
        try
        {
            // sv-SE writes a minus sign as U+2212, tr-TR has a different upper/lower case for "i".
            foreach (var name in new[] { "tr-TR", "sv-SE", "de-DE" })
            {
                CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = new CultureInfo(name);
                Generator.Generate(DemoSets.GuestPicnic(), "kaan", "INAV 9.1.x", 10).Text.ShouldBe(first.Text);
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = culture;
        }
    }

    [Fact]
    public void Header_Names_Set_Version_Target_Slots_And_The_Hash_Of_The_Body()
    {
        var script = Generate(DemoSets.GuestPicnic(), 10);
        var lines = script.Text.Split('\n');

        lines.Take(9).ShouldBe([
            "# ATMACA configuration script - paste into the INAV CLI",
            "# Set: Guest - Picnic, v1, guest",
            "# Set saved: 2026-11-28 18:10 UTC by kaan",
            "# Target: INAV 9.1.x (template inav-9.1)",
            "# Logic conditions 10-46 (37 slots)",
            "# SHA-256 of the lines below this header:",
            "# " + script.Hash[..32],
            "# " + script.Hash[32..],
            "#"
        ]);
        ConfigurationScriptGenerator.BodyHash(script.Text).ShouldBe(script.Hash);
        script.Hash.Length.ShouldBe(64);
        (script.FirstSlot, script.LastSlot).ShouldBe((10, 46));
    }

    [Fact]
    public void Another_First_Slot_Moves_Every_Reference()
    {
        var at10 = Generate(DemoSets.OwnerField(), 10);
        var at24 = Generate(DemoSets.OwnerField(), 24);

        var logic10 = LogicLines(at10.Text).ToList();
        var logic24 = LogicLines(at24.Text).ToList();
        logic24.Count.ShouldBe(logic10.Count);
        logic24.Select(l => l.Slot).ShouldBe(logic10.Select(l => l.Slot + 14));
        logic24.Select(l => l.Activator).ShouldBe(logic10.Select(l => l.Activator == -1 ? -1 : l.Activator + 14));
        at24.Hash.ShouldNotBe(at10.Hash);
    }

    // ---------------------------------------------------------------- what the CLI accepts

    [Theory]
    [InlineData("picnic", 0)]
    [InlineData("owner", 24)]
    public void Every_Line_Fits_The_INAV_CLI(string set, int firstSlot)
    {
        var text = Generate(Set(set), firstSlot).Text;

        text.ShouldEndWith("\nsave\n");
        text.ShouldNotContain("\r");
        foreach (var line in text.TrimEnd('\n').Split('\n'))
        {
            line.Length.ShouldBeLessThanOrEqualTo(InavCliWriter.MaxLineLength, line);
            line.ShouldAllBe(c => c >= ' ' && c <= '~', line);
            if (!line.StartsWith('#'))
            {
                line.ShouldNotContain('#', "comments stand on lines of their own: " + line);
            }
        }
    }

    [Theory]
    [InlineData("picnic", 0)]
    [InlineData("owner", 24)]
    public void Logic_Lines_Pass_The_Checks_Of_The_CLI_Parser(string set, int firstSlot)
    {
        var script = Generate(Set(set), firstSlot);

        // src/main/fc/cli.c processCliLogic (9.1.0)
        var conditions = LogicLines(script.Text).ToList();
        conditions.Select(c => c.Slot).ShouldBe(Enumerable.Range(firstSlot, script.SlotCount));
        foreach (var c in conditions)
        {
            c.Values.Length.ShouldBe(9);
            c.Slot.ShouldBeInRange(0, 63);
            c.Values[1].ShouldBe(1); // enabled
            c.Activator.ShouldBeInRange(-1, 63);
            c.Values[3].ShouldBeInRange(0, 56); // < LOGIC_CONDITION_LAST
            c.Values[4].ShouldBeInRange(0, 7);  // < LOGIC_CONDITION_OPERAND_TYPE_LAST
            c.Values[5].ShouldBeInRange(-1_000_000, 1_000_000);
            c.Values[6].ShouldBeInRange(0, 7);
            c.Values[7].ShouldBeInRange(-1_000_000, 1_000_000);
            c.Values[8].ShouldBe(0); // flags

            // Activators and LC operands refer to conditions of this script that are evaluated earlier.
            if (c.Activator != -1)
            {
                c.Activator.ShouldBeInRange(firstSlot, c.Slot - 1);
            }

            foreach (var (type, value) in new[] { (c.Values[4], c.Values[5]), (c.Values[6], c.Values[7]) })
            {
                if (type == 4)
                {
                    value.ShouldBeInRange(firstSlot, c.Slot - 1);
                }
            }
        }

        script.Explanations.Select(e => e.Slot).ShouldBe(conditions.Select(c => c.Slot));
    }

    /// <summary>Names, tables and limits from src/main/fc/settings.yaml at tag 9.1.0.</summary>
    private static readonly Dictionary<string, Func<string, bool>> Inav91Settings = new()
    {
        ["nav_rth_altitude"] = v => Int(v) is >= 0 and <= 65000,
        ["nav_rth_alt_mode"] = v => v is "CURRENT" or "EXTRA" or "FIXED" or "MAX" or "AT_LEAST",
        ["nav_rth_climb_first"] = v => v is "OFF" or "ON" or "ON_FW_SPIRAL",
        ["nav_rth_trackback_mode"] = v => v is "OFF" or "ON" or "FS",
        ["nav_rth_trackback_distance"] = v => Int(v) is >= 50 and <= 2000,
        ["nav_rth_allow_landing"] = v => v is "NEVER" or "ALWAYS" or "FS_ONLY",
        ["nav_disarm_on_landing"] = v => v is "OFF" or "ON",
        ["nav_land_slowdown_minalt"] = v => Int(v) is >= 50 and <= 1000,
        ["nav_land_minalt_vspd"] = v => Int(v) is >= 50 and <= 500,
        ["nav_land_maxalt_vspd"] = v => Int(v) is >= 100 and <= 2000,
        ["failsafe_procedure"] = v => v is "LAND" or "DROP" or "RTH" or "NONE",
        ["failsafe_min_distance"] = v => Int(v) is >= 0 and <= 65000,
        ["failsafe_min_distance_procedure"] = v => v is "LAND" or "DROP" or "RTH" or "NONE",
        ["failsafe_throttle_low_delay"] = v => Int(v) is >= 0 and <= 300,
        ["nav_mc_althold_throttle"] = v => v is "STICK" or "MID_STICK" or "HOVER",
        ["nav_manual_speed"] = v => Int(v) is >= 10 and <= 2000,
        ["nav_mc_manual_climb_rate"] = v => Int(v) is >= 10 and <= 2000,
        ["nav_max_altitude"] = v => Int(v) is >= 0 and <= 65000,
        ["vbat_min_cell_voltage"] = v => Int(v) is >= 100 and <= 500
    };

    private static int Int(string value) => int.Parse(value, CultureInfo.InvariantCulture);

    [Theory]
    [InlineData("picnic")]
    [InlineData("park")]
    [InlineData("owner")]
    public void Settings_Exist_In_INAV_9_1_And_Stay_Within_Their_Limits(string set)
    {
        var settings = Generate(Set(set), 0).Text.Split('\n')
            .Where(l => l.StartsWith("set ", StringComparison.Ordinal))
            .Select(l => l["set ".Length..].Split(" = "))
            .ToDictionary(p => p[0], p => p[1]);

        settings.Keys.ShouldBe(Inav91Settings.Keys, ignoreOrder: true);
        foreach (var (name, value) in settings)
        {
            Inav91Settings[name](value).ShouldBeTrue($"{name} = {value}");
        }

        // The extreme values of the editor ranges stay within the INAV limits as well.
        var extreme = new SafetyParameterSet(Guid.NewGuid(), "Extreme", PilotType.Owner,
            new FenceRule(SafetyParameterLimits.RadiusMax, SafetyParameterLimits.FenceAltitudeMax, 150, SafetyParameterLimits.FenceConfirmMax),
            new BatteryRthRule(SafetyParameterLimits.CapacityMax, 0.40, 0, SafetyParameterLimits.ReturnCostMax, 10, 30,
                SafetyParameterLimits.CriticalCellVoltageMax),
            new ReturnSettings(120, 120, SafetyParameterLimits.TrackbackMax, SafetyParameterLimits.SlowdownAltitudeMax,
                SafetyParameterLimits.LandingSpeedHighMax, SafetyParameterLimits.LandingSpeedLowMax,
                SafetyParameterLimits.FailsafeMinDistanceMax, 120, SafetyParameterLimits.EasyMaxSpeedMax,
                SafetyParameterLimits.EasyMaxClimbRateMax));
        foreach (var line in Generate(extreme, 0).Text.Split('\n').Where(l => l.StartsWith("set ", StringComparison.Ordinal)))
        {
            var parts = line["set ".Length..].Split(" = ");
            Inav91Settings[parts[0]](parts[1]).ShouldBeTrue(line);
        }
    }

    [Fact]
    public void Failsafe_Never_Drops()
    {
        var text = Generate(DemoSets.GuestPicnic(), 0).Text;

        text.ShouldContain("\nset failsafe_procedure = RTH\n");
        text.ShouldContain("\nset failsafe_min_distance_procedure = LAND\n");
        text.ShouldNotContain("DROP\n");
        // The descents in place hold the throttle low: an RC loss must never be taken for "landed" (JustDisarm).
        text.ShouldContain("\nset failsafe_throttle_low_delay = 0\n");
    }

    [Fact]
    public void Guest_Returns_Climb_To_At_Least_The_Fence_Return_Altitude()
    {
        // A1: AT_LEAST, so a battery or failsafe return at 20 m does not descend to 8 m on the way home.
        var script = Generate(DemoSets.GuestPicnic(), 0);

        script.Text.ShouldContain("\nset nav_rth_altitude = 800\nset nav_rth_alt_mode = AT_LEAST\n");
        script.Notes.ShouldContain(n => n.Contains("at least the fence-return altitude of 8 m"));
        Generate(DemoSets.OwnerField(), 0).Text.ShouldContain("\nset nav_rth_altitude = 3000\nset nav_rth_alt_mode = AT_LEAST\n");
    }

    [Theory]
    [InlineData("picnic")]
    [InlineData("owner")]
    public void Easy_Mode_Holds_The_Altitude_With_A_Centred_Throttle(string set)
    {
        // SCN-01 step 5: the neutral point of altitude hold is the stick centre, not the stick position at the
        // moment altitude hold engages (INAV default STICK).
        Generate(Set(set), 0).Text.ShouldContain("\nset nav_mc_althold_throttle = MID_STICK\n");
    }

    // ---------------------------------------------------------------- errors (UC-24 exceptions)

    [Theory]
    [InlineData(28, true)]   // 28 + 37 = 65 > 64
    [InlineData(27, false)]
    [InlineData(-1, true)]
    public void Not_Enough_Free_Slots(int firstSlot, bool fails)
    {
        if (!fails)
        {
            Generate(DemoSets.GuestPicnic(), firstSlot).LastSlot.ShouldBe(63);
            return;
        }

        var exception = Should.Throw<BusinessException>(() => Generate(DemoSets.GuestPicnic(), firstSlot));
        exception.Code.ShouldBe(GroundStationDomainErrorCodes.ScriptNotEnoughSlots);
        exception.Data["Required"].ShouldBe(37);
        exception.Data["LastAllowed"].ShouldBe(27);
    }

    [Theory]
    [InlineData("8.0.1")]
    [InlineData("10.0")]
    [InlineData("latest")]
    public void Unsupported_Firmware_Lists_The_Supported_Versions(string firmware)
    {
        var exception = Should.Throw<BusinessException>(() =>
            Generator.Generate(DemoSets.GuestPicnic(), "kaan", firmware, 10));

        exception.Code.ShouldBe(GroundStationDomainErrorCodes.ScriptFirmwareUnsupported);
        exception.Data["Supported"].ShouldBe("INAV 9.1.x");
    }

    [Theory]
    [InlineData("9.1")]
    [InlineData("9.1.0")]
    [InlineData("INAV 9.1.x")]
    [InlineData("inav_9.1.0_GEPRCF405")]
    public void Any_9_1_Release_Selects_The_Template(string firmware)
    {
        Generator.FindTemplate(firmware).ShouldNotBeNull().Id.ShouldBe("inav-9.1");
    }

    [Fact]
    public void An_Invalid_Set_Is_Validated_Again_Before_Generation()
    {
        var invalid = new SafetyParameterSet(Guid.NewGuid(), "Guest – Picnic", PilotType.Guest,
            new FenceRule(40, 20, 10, 1.0), DemoSets.Battery(0.88), DemoSets.GuestReturn(15, 30, 4));

        Should.Throw<SafetyParameterSetInvalidException>(() => Generate(invalid, 10));
    }

    // ---------------------------------------------------------------- flying the logic (UC-11 … UC-13)

    private const int RthChannel = Inav91ScriptTemplate.RthSwitchChannel;
    private const int FenceSwitch = Inav91ScriptTemplate.FenceSwitchChannel;
    private const int LandingButton = Inav91ScriptTemplate.LandingButtonChannel;

    private static InavLogicSimulator Fly(SafetyParameterSet set) => new(Generate(set, 10).Text);

    /// <summary>
    /// INAV's RC channel order seen by logic conditions (src/main/fc/rc_controls.h rc_alias, 1-based), independent
    /// of the template's constants: the rcmap turns receiver CH3 (AETR) into channel 4.
    /// </summary>
    private static class InavRc
    {
        public const int Roll = 1, Pitch = 2, Yaw = 3, Throttle = 4;
    }

    private static bool Returning(InavLogicSimulator drone) =>
        drone.Overrides.TryGetValue(RthChannel, out var value) && value == Inav91ScriptTemplate.RthChannelValue;

    /// <summary>Easy mode forced, sticks centred and the throttle held low: a descent in place.</summary>
    private static bool DescendingInPlace(InavLogicSimulator drone) =>
        drone.Overrides.GetValueOrDefault(Inav91ScriptTemplate.ModeSwitchChannel) == Inav91ScriptTemplate.EasyModeValue &&
        drone.Overrides.GetValueOrDefault(InavRc.Roll) == Inav91ScriptTemplate.StickCentre &&
        drone.Overrides.GetValueOrDefault(InavRc.Pitch) == Inav91ScriptTemplate.StickCentre &&
        drone.Overrides.GetValueOrDefault(InavRc.Throttle) == Inav91ScriptTemplate.ThrottleLow &&
        !drone.Overrides.ContainsKey(InavRc.Yaw);

    private static bool NoOverride(InavLogicSimulator drone) => drone.Overrides.Count == 0;

    /// <summary>Easy mode and low throttle, but the pilot keeps the roll and pitch sticks (UC-08 step 4).</summary>
    private static bool LandingWithPilotCorrection(InavLogicSimulator drone) =>
        drone.Overrides.GetValueOrDefault(Inav91ScriptTemplate.ModeSwitchChannel) == Inav91ScriptTemplate.EasyModeValue &&
        drone.Overrides.GetValueOrDefault(InavRc.Throttle) == Inav91ScriptTemplate.ThrottleLow &&
        !drone.Overrides.ContainsKey(InavRc.Roll) &&
        !drone.Overrides.ContainsKey(InavRc.Pitch) &&
        !drone.Overrides.ContainsKey(InavRc.Yaw);

    [Fact]
    public void Landing_Button_Lands_In_Place_With_Pilot_Correction()
    {
        var drone = Fly(DemoSets.GuestPicnic());
        drone.Altitude = 1500;
        drone.HomeDistance = 20;
        drone.Channels[LandingButton] = 2000;
        drone.Run(40);

        LandingWithPilotCorrection(drone).ShouldBeTrue();

        drone.Channels[LandingButton] = 1000; // pressed again: cancelled (UC-08 8.1)
        drone.Run(40);
        NoOverride(drone).ShouldBeTrue();
    }

    [Fact]
    public void Landing_Button_Ends_The_Fence_Return_Which_Resumes_When_Cancelled()
    {
        // UC-12 12.2 and NFR-R2: the pilot's safety command (3) outranks the geofence (5).
        var drone = Fly(DemoSets.GuestPicnic());
        drone.Altitude = 800;
        drone.HomeDistance = 45;
        drone.Run(1100);
        Returning(drone).ShouldBeTrue();

        drone.Channels[LandingButton] = 2000;
        drone.Run(40);
        Returning(drone).ShouldBeFalse();
        drone.Overrides[RthChannel].ShouldBe(Inav91ScriptTemplate.RthOffValue);
        LandingWithPilotCorrection(drone).ShouldBeTrue();

        drone.Channels[LandingButton] = 1000;
        drone.Run(40);
        Returning(drone).ShouldBeTrue("the fence latch is still set");
    }

    [Fact]
    public void Guest_Fence_Breach_Return_And_Release()
    {
        // Guest – Picnic: R 40 m, H 20 m, m 10 m, 1 s
        var drone = Fly(DemoSets.GuestPicnic());
        drone.Altitude = 800;
        drone.HomeDistance = 39;
        drone.Run(3000);
        Returning(drone).ShouldBeFalse("inside the fence");

        drone.HomeDistance = 45;
        drone.Run(900);
        Returning(drone).ShouldBeFalse("not yet confirmed");
        drone.Run(200);
        Returning(drone).ShouldBeTrue("outside for 1 s");

        drone.HomeDistance = 31;
        drone.Altitude = 1500; // still above H − m: the horizontal release depends on the distance only (UC-12 step 5)
        drone.Run(2000);
        Returning(drone).ShouldBeTrue("between R − m and R the return continues");

        drone.HomeDistance = 29;
        drone.Run(40);
        Returning(drone).ShouldBeFalse("released inside R − m");
        NoOverride(drone).ShouldBeTrue("the guest flies in Easy mode again");

        drone.HomeDistance = 35;
        drone.Run(3000);
        Returning(drone).ShouldBeFalse("hysteresis: no new breach inside R");
    }

    [Fact]
    public void Guest_Altitude_Breach_Descends_In_Place_Until_Below_H_Minus_M()
    {
        // UC-12 12.1: descend vertically while holding position; Guest – Picnic: H 20 m, m 10 m
        var drone = Fly(DemoSets.GuestPicnic());
        drone.HomeDistance = 20;
        drone.Altitude = 2050;
        drone.Run(900);
        NoOverride(drone).ShouldBeTrue("not yet confirmed");
        drone.Run(200);
        DescendingInPlace(drone).ShouldBeTrue();
        Returning(drone).ShouldBeFalse("an altitude breach does not fly home");

        drone.Altitude = 1200;
        drone.Run(1000);
        DescendingInPlace(drone).ShouldBeTrue("still above H − m = 10 m");

        drone.Altitude = 950;
        drone.Run(40);
        NoOverride(drone).ShouldBeTrue("released below H − m");
    }

    [Fact]
    public void Horizontal_And_Altitude_Breach_Together_Return_First_And_Then_Descend()
    {
        // A1 with AT_LEAST: the return keeps the breach altitude (RTH outranks Easy in INAV), the descent in place
        // follows once the drone is inside R − m. Guest – Park: R 50 m, H 30 m, m 15 m.
        var drone = Fly(DemoSets.GuestPark());
        drone.HomeDistance = 55;
        drone.Altitude = 3300;
        drone.Run(1100);
        Returning(drone).ShouldBeTrue("both latches set: the RTH switch is held");
        DescendingInPlace(drone).ShouldBeTrue("the descent overrides are set too, but NAV RTH outranks the Easy box");

        drone.HomeDistance = 40;
        drone.Run(1000);
        Returning(drone).ShouldBeTrue("between R − m and R the return continues");

        drone.HomeDistance = 34;
        drone.Run(40);
        Returning(drone).ShouldBeFalse("released inside R − m");
        DescendingInPlace(drone).ShouldBeTrue("still above H − m = 15 m: now the drone descends in place");

        drone.Altitude = 1600;
        drone.Run(1000);
        DescendingInPlace(drone).ShouldBeTrue();

        drone.Altitude = 1450;
        drone.Run(40);
        NoOverride(drone).ShouldBeTrue("inside the release boundary: the guest flies in Easy mode");

        drone.HomeDistance = 45;
        drone.Altitude = 2500;
        drone.Run(3000);
        NoOverride(drone).ShouldBeTrue("no new breach inside R and H");
    }

    [Fact]
    public void A_Failsafe_Releases_The_Descent_In_Place_Until_The_Pilot_Takes_Over()
    {
        // A9 / NFR-R2: during a failsafe the failsafe procedure flies; the sticks are not overridden, so the stick
        // check of INAV (roll, pitch, yaw) ends the failsafe when the link returns.
        var drone = Fly(DemoSets.GuestPark());
        drone.HomeDistance = 40;
        drone.Altitude = 3300;
        drone.Run(1100);
        DescendingInPlace(drone).ShouldBeTrue("altitude breach");

        drone.Failsafe = true;
        drone.Run(40);
        foreach (var channel in new[]
                 {
                     InavRc.Roll, InavRc.Pitch, InavRc.Yaw, InavRc.Throttle, Inav91ScriptTemplate.ModeSwitchChannel
                 })
        {
            drone.Overrides.ContainsKey(channel).ShouldBeFalse($"CH{channel} is free during the failsafe");
        }

        drone.Failsafe = false; // the pilot moved a stick: INAV ends the failsafe
        drone.Run(40);
        DescendingInPlace(drone).ShouldBeTrue("the fence latch is still set: the descent resumes");
    }

    [Fact]
    public void A_Failsafe_Also_Pauses_The_Critical_Landing_And_The_Landing_Button()
    {
        var drone = Fly(DemoSets.GuestPark());
        drone.Altitude = 1500;
        drone.CellVoltage = 320;
        drone.Channels[LandingButton] = 2000;
        drone.Run(5200);
        DescendingInPlace(drone).ShouldBeTrue();

        drone.Failsafe = true;
        drone.Run(40);
        drone.Overrides.Keys.ToArray().ShouldBe([RthChannel], "only the RTH switch is held off, which the failsafe RTH ignores");

        drone.Failsafe = false;
        drone.Run(40);
        DescendingInPlace(drone).ShouldBeTrue("latched: the landing continues after the failsafe");
    }

    [Fact]
    public void While_Disarmed_SB_Is_Held_In_Normal_So_The_Drone_Can_Arm_With_SB_On_Easy()
    {
        // Found in INAV 9.1 SITL: arming is refused while NAV POSHOLD (part of Easy) is selected.
        var drone = Fly(DemoSets.GuestPark());
        drone.Armed = false;
        drone.Channels[LandingButton] = 2000; // even with a landing request on the ground
        drone.Run(40);
        drone.Overrides[Inav91ScriptTemplate.ModeSwitchChannel].ShouldBe(Inav91ScriptTemplate.NormalModeValue);

        drone.Armed = true;
        drone.Reset();
        drone.Channels[LandingButton] = 1000;
        drone.Run(40);
        NoOverride(drone).ShouldBeTrue("armed: SB selects Easy again");
    }

    [Theory]
    [InlineData("picnic")]
    [InlineData("owner")]
    public void The_Yaw_Stick_Is_Never_Overridden(string set)
    {
        // Found in INAV 9.1 SITL: LC channel 3 is the yaw stick, not the throttle (receiver CH3 with AETR).
        var overridden = LogicLines(Generate(Set(set), 0).Text)
            .Where(l => l.Values[3] == 38)
            .Select(l => l.Values[5])
            .ToList();

        overridden.ShouldContain(InavRc.Throttle);
        overridden.ShouldNotContain(InavRc.Yaw);
    }

    [Fact]
    public void Throttle_Is_Never_Held_Low_Without_Altitude_Hold()
    {
        // If the mode switch did not give altitude hold, a low throttle would stop the motors.
        var drone = Fly(DemoSets.GuestPicnic());
        drone.AltitudeControl = false;
        drone.Altitude = 2500;
        drone.Run(1100);

        drone.Overrides.GetValueOrDefault(Inav91ScriptTemplate.ModeSwitchChannel).ShouldBe(Inav91ScriptTemplate.EasyModeValue);
        drone.Overrides.ContainsKey(InavRc.Throttle).ShouldBeFalse();
    }

    [Fact]
    public void Critical_Voltage_Lands_In_Place_And_Outranks_The_Battery_Return()
    {
        // UC-11 11.0.E1 and NFR-R2: critical-voltage landing (2) before battery RTH (4) and fence (5).
        var drone = Fly(DemoSets.GuestPark());
        drone.Altitude = 1500;
        drone.HomeDistance = 30;
        drone.MahDrawn = 2300; // battery return due as well
        drone.Run(8000);
        Returning(drone).ShouldBeTrue();

        drone.CellVoltage = 325; // below 3.30 V
        drone.Run(4900);
        Returning(drone).ShouldBeTrue("not yet 5 s");
        drone.Run(200);
        Returning(drone).ShouldBeFalse();
        DescendingInPlace(drone).ShouldBeTrue();
        drone.Overrides[RthChannel].ShouldBe(Inav91ScriptTemplate.RthOffValue, "even the pilot's RTH switch is overruled");

        drone.CellVoltage = 340; // recovers under lower load: the landing continues (latched)
        drone.Run(3000);
        DescendingInPlace(drone).ShouldBeTrue();
    }

    [Fact]
    public void A_Voltage_That_Is_Not_Measured_Is_Not_Critical()
    {
        var drone = Fly(DemoSets.GuestPark());
        drone.CellVoltage = 0; // no cell count detected
        drone.Run(10000);

        NoOverride(drone).ShouldBeTrue();
    }

    [Fact]
    public void A_Short_Glitch_Does_Not_Trigger_The_Fence()
    {
        var drone = Fly(DemoSets.GuestPicnic());
        drone.HomeDistance = 20;
        drone.Run(1000);
        drone.HomeDistance = 80;
        drone.Run(600);
        drone.HomeDistance = 20;
        drone.Run(5000);

        Returning(drone).ShouldBeFalse();
    }

    [Fact]
    public void Guest_Set_Ignores_The_Cancel_Position()
    {
        var drone = Fly(DemoSets.GuestPicnic());
        drone.Channels[FenceSwitch] = 2000; // CANCEL, if the owner profile were used by mistake
        drone.HomeDistance = 45;
        drone.Run(1100);

        Returning(drone).ShouldBeTrue();
    }

    [Fact]
    public void Battery_Return_Starts_After_Warning_And_Holds_While_Flying_Home()
    {
        // Guest – Park: T(d) = 3000 · 0.8 − 150 − 0.9 · d = 2250 − 0.9 d; at 300 m: 1980 mAh
        var drone = Fly(DemoSets.GuestPark());
        drone.Altitude = 800;
        drone.HomeDistance = 30; // inside the fence
        drone.MahDrawn = 2000;
        drone.Run(1000);
        Returning(drone).ShouldBeFalse("T(30 m) = 2223 mAh");

        drone.MahDrawn = 2230;
        drone.Run(1900);
        Returning(drone).ShouldBeFalse("confirmation (2 s) running");
        drone.Run(5200);
        Returning(drone).ShouldBeTrue("after 2 s + 5 s warning");

        drone.HomeDistance = 3;  // T(3 m) = 2247 > 2230: the condition is false again
        drone.Run(5000);
        Returning(drone).ShouldBeTrue("the latch keeps the return going");

        drone.Reset(); // landed and disarmed
        drone.Run(100);
        Returning(drone).ShouldBeFalse();
    }

    [Fact]
    public void Battery_Threshold_Depends_On_The_Distance()
    {
        // Same charge, farther away: returns, because k · d makes T(d) smaller (UC-11).
        var near = Fly(DemoSets.GuestPark());
        var far = Fly(DemoSets.GuestPark());
        near.HomeDistance = 30;
        far.HomeDistance = 45; // both inside the fence (R 50 m)
        near.MahDrawn = far.MahDrawn = 2215; // T(30) = 2223, T(45) = 2209.5
        near.Run(8000);
        far.Run(8000);

        Returning(near).ShouldBeFalse();
        Returning(far).ShouldBeTrue();
    }

    [Fact]
    public void Owner_Fence_Follows_SC_And_Cancel_Clears_The_Latches()
    {
        // Owner – Field: R 300 m, H 120 m, m 20 m
        var drone = Fly(DemoSets.OwnerField());
        drone.Altitude = 3000;
        drone.HomeDistance = 320;

        drone.Channels[FenceSwitch] = 1500; // FENCE OFF
        drone.Run(3000);
        Returning(drone).ShouldBeFalse("fence off");

        drone.Channels[FenceSwitch] = 1000; // FENCE ON: already outside for 3 s, evaluated immediately
        drone.Run(40);
        Returning(drone).ShouldBeTrue();

        drone.Channels[FenceSwitch] = 2000; // CANCEL
        drone.Run(40);
        Returning(drone).ShouldBeFalse("owner cancels (UC-13)");

        drone.MahDrawn = 2200; // T(320) = 1962: battery return due
        drone.Run(10000);
        Returning(drone).ShouldBeFalse("automatic triggers stay off while SC is in CANCEL");

        drone.Channels[FenceSwitch] = 1500; // leave CANCEL, fence off
        drone.Run(40);
        Returning(drone).ShouldBeTrue("battery check runs again immediately (UC-13 step 6)");
    }

    [Fact]
    public void Owner_Cancel_Does_Not_Stop_A_Critical_Landing()
    {
        var drone = Fly(DemoSets.OwnerField());
        drone.Channels[FenceSwitch] = 2000; // CANCEL
        drone.Altitude = 3000;
        drone.CellVoltage = 320;
        drone.Run(5200);

        DescendingInPlace(drone).ShouldBeTrue();
    }

    [Fact]
    public void Owner_Altitude_Breach_Only_With_The_Fence_On()
    {
        // Owner – Field: H 120 m
        var drone = Fly(DemoSets.OwnerField());
        drone.Altitude = 12100;
        drone.Channels[FenceSwitch] = 1500; // FENCE OFF
        drone.Run(2000);
        NoOverride(drone).ShouldBeTrue();

        drone.Channels[FenceSwitch] = 1000; // FENCE ON
        drone.Run(40);
        DescendingInPlace(drone).ShouldBeTrue();
    }

    // ---------------------------------------------------------------- helpers

    private sealed record LogicLine(int Slot, int Activator, int[] Values);

    private static IEnumerable<LogicLine> LogicLines(string text) =>
        text.Split('\n')
            .Where(l => l.StartsWith("logic ", StringComparison.Ordinal))
            .Select(l => l["logic ".Length..].Split(' ').Select(v => int.Parse(v, CultureInfo.InvariantCulture)).ToArray())
            .Select(v => new LogicLine(v[0], v[2], v));
}
