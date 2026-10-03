using System;
using System.Collections.Generic;
using System.Globalization;
using Atmaca.GroundStation.Pilots;
using Volo.Abp.DependencyInjection;
using static Atmaca.GroundStation.ParameterSets.Scripts.Inav91;

namespace Atmaca.GroundStation.ParameterSets.Scripts;

/// <summary>
/// Template for INAV 9.1.x. Setting names, units and limits are from src/main/fc/settings.yaml at tag 9.1.0, the
/// logic-condition IDs from src/main/programming/logic_condition.h (see <see cref="Inav91"/>), the semantics of
/// activator, sticky, delay and RC override from logic_condition.c and rx.c (docs/inav-notes.md).
/// <para>
/// The safety functions are logic conditions that override RC channels, which INAV reads for the flight modes and
/// the sticks (rxGetChannelValue): a horizontal fence breach and the battery return hold the RTH switch high
/// (RAD Figures 8 and 9); an altitude breach, the critical-voltage landing and the landing button switch to Easy
/// mode and hold the throttle low, so the drone descends in place and the landing detector disarms it on
/// touchdown (UC-12 12.1, UC-11 11.0.E1, UC-08; INAV has no landing mode a logic condition could select). The
/// conditions arbitrate the control authority in the order of NFR-R2 and RAD Figure 12; during a failsafe they
/// release the sticks, the mode switch and the throttle, so the failsafe procedure and its stick check are unaffected.
/// A guest set ignores the SC switch, so nothing on the transmitter can switch the fence or the battery return
/// off (NFR-R5); an owner set follows SC: FENCE ON low, FENCE OFF mid, CANCEL high (UC-13).
/// </para>
/// </summary>
[ExposeServices(typeof(IConfigurationScriptTemplate))]
public class Inav91ScriptTemplate : IConfigurationScriptTemplate, ITransientDependency
{
    // Logic conditions address RC channels in INAV's order after the rcmap (rc_controls.h rc_alias, 1-based):
    // 1 roll, 2 pitch, 3 yaw, 4 throttle, 5+ = receiver CH5+. With the default AETR map the throttle stick is
    // receiver CH3 but INAV channel 4 (docs/inav-notes.md).
    public const int RollChannel = 1;
    public const int PitchChannel = 2;

    /// <summary>INAV channel 4 = THROTTLE (receiver CH3 with AETR). Channel 3 would be the yaw stick.</summary>
    public const int ThrottleChannel = 4;

    // ATMACA switches (EdgeTX models, RAD Figure 14): receiver CH5 and up keep their numbers in INAV.

    /// <summary>SB: EASY (low) / NORMAL / SPORT. The Modes tab must select Easy (angle + position and altitude hold) for <see cref="EasyModeValue"/>.</summary>
    public const int ModeSwitchChannel = 6;

    /// <summary>SC: FENCE ON (low) / FENCE OFF (mid) / CANCEL (high).</summary>
    public const int FenceSwitchChannel = 7;

    /// <summary>SD: NORMAL (low) / RTH (high). The Modes tab must activate NAV RTH for <see cref="RthChannelValue"/>.</summary>
    public const int RthSwitchChannel = 8;

    /// <summary>SE: one-button landing; the EdgeTX model holds the channel high while a landing is requested (UC-08).</summary>
    public const int LandingButtonChannel = 9;

    /// <summary>SB in NORMAL: angle mode without the navigation modes of Easy.</summary>
    public const int NormalModeValue = 1500;

    public const int RthChannelValue = 2000;
    public const int RthOffValue = 1000;
    public const int EasyModeValue = 1000;
    public const int StickCentre = 1500;

    /// <summary>Lowest stick: with altitude hold the drone descends at nav_mc_manual_climb_rate (navigation_multicopter.c).</summary>
    public const int ThrottleLow = 1000;

    /// <summary>UC-11 11.0.E1: the cell voltage must stay below the critical level for 5 s.</summary>
    public const double CriticalVoltageSeconds = 5.0;

    /// <summary>Below this the voltage is not measured (0 without a detected cell count), not low.</summary>
    private const int MeasuredCellVoltage = 100;

    private const int GuestConditions = 37;
    private const int OwnerConditions = 40;

    public string Id => "inav-9.1";

    public string FirmwareSeries => "9.1";

    public string DisplayName => "INAV 9.1.x";

    public int MaxLogicConditions => Inav91.MaxLogicConditions;

    public int LogicConditionCount(PilotType setType) => setType == PilotType.Guest ? GuestConditions : OwnerConditions;

    public ScriptBody Build(SafetyParameterSet set, int firstSlot)
    {
        var fence = set.FenceRule;
        var battery = set.BatteryRthRule;
        var settings = set.ReturnSettings;
        var guest = set.Type == PilotType.Guest;
        var cli = new InavCliWriter(firstSlot);
        var notes = new List<string>();

        cli.Section("channel map (check against the EdgeTX models)");
        cli.Comment($"CH1-4 AETR, CH{ModeSwitchChannel} SB (EASY low), CH{FenceSwitchChannel} SC,");
        cli.Comment($"CH{RthSwitchChannel} SD (RTH high), CH{LandingButtonChannel} SE (landing high)");
        cli.Comment("Logic RC numbers are INAV's: 1 roll 2 pitch 3 yaw");
        cli.Comment("4 throttle (= CH3 with AETR), 5 and up = CH5 and up");

        // ---------------------------------------------------------------- settings

        cli.Section("return to home (UC-09)");
        if (guest)
        {
            cli.Comment("Guest: every return climbs to at least the fence-return");
            cli.Comment("altitude and never descends on the way home.");
            notes.Add($"INAV 9.1 has a single RTH altitude. In a guest set every return (fence, battery, failsafe " +
                      $"and the RTH switch) climbs to at least the fence-return altitude of " +
                      $"{M(settings.FenceReturnAltitude)} and otherwise keeps its altitude (AT_LEAST), so a return never " +
                      $"descends towards trees on the way home; the RTH altitude of the set ({M(settings.RthAltitude)}) " +
                      "is not used. A return that starts above H (horizontal and altitude breach together) flies home " +
                      "at that altitude and descends in place once it is inside R − m.");
        }
        else
        {
            notes.Add($"INAV 9.1 has a single RTH altitude. In an owner set a fence return flies at the RTH altitude " +
                      $"({M(settings.RthAltitude)}, at least); the fence-return altitude of the set " +
                      $"({M(settings.FenceReturnAltitude)}) is not used.");
        }

        cli.Set("nav_rth_altitude", Cm(guest ? settings.FenceReturnAltitude : settings.RthAltitude));
        cli.Set("nav_rth_alt_mode", "AT_LEAST");
        cli.Set("nav_rth_climb_first", "ON");
        cli.Set("nav_rth_trackback_mode", "ON");
        cli.Set("nav_rth_trackback_distance", Whole(settings.TrackbackDistance));
        cli.Set("nav_rth_allow_landing", "ALWAYS");
        cli.Comment("Also disarms after the descents in Easy mode below.");
        cli.Set("nav_disarm_on_landing", "ON");

        cli.Section($"landing: {Ms(settings.LandingSpeedLow)} below {M(settings.SlowdownAltitude)}");
        cli.Set("nav_land_slowdown_minalt", Cm(settings.SlowdownAltitude));
        cli.Set("nav_land_minalt_vspd", Cm(settings.LandingSpeedLow));
        cli.Set("nav_land_maxalt_vspd", Cm(settings.LandingSpeedHigh));

        cli.Section($"failsafe: RTH, land within {M(settings.FailsafeMinDistance)}");
        cli.Comment("Never DROP (NFR-R1); INAV's default near home is DROP.");
        cli.Set("failsafe_procedure", "RTH");
        cli.Set("failsafe_min_distance", Cm(settings.FailsafeMinDistance));
        cli.Set("failsafe_min_distance_procedure", "LAND");
        cli.Comment("No disarm for a low throttle: descents hold it low.");
        cli.Set("failsafe_throttle_low_delay", 0);

        cli.Section("limits: Easy mode, altitude ceiling, battery");
        cli.Comment("Easy: a centred throttle stick holds the altitude.");
        cli.Set("nav_mc_althold_throttle", "MID_STICK");
        cli.Set("nav_manual_speed", Cm(settings.EasyMaxSpeed));
        cli.Set("nav_mc_manual_climb_rate", Cm(settings.EasyMaxClimbRate));
        cli.Set("nav_max_altitude", Cm(settings.GlobalMaxAltitude));
        cli.Set("vbat_min_cell_voltage", Cm(battery.CriticalCellVoltage));

        // ---------------------------------------------------------------- owner switch SC (UC-13)

        var fenceOn = Always;
        var automaticAllowed = Always;
        if (!guest)
        {
            cli.Section($"owner switch SC (CH{FenceSwitchChannel}): ON / OFF / CANCEL");
            fenceOn = cli.Logic(Always, Low, Rc(FenceSwitchChannel), None,
                "SC low: fence on",
                $"SC (CH{FenceSwitchChannel}) in FENCE ON (below 1333 us): the fence is enforced.");
            var cancel = cli.Logic(Always, High, Rc(FenceSwitchChannel), None,
                "SC high: CANCEL",
                $"SC (CH{FenceSwitchChannel}) in CANCEL (above 1666 us): the owner cancels the automatic returns (UC-13).");
            automaticAllowed = cli.Logic(Always, Not, Lc(cancel), None,
                $"not CANCEL (LC {cancel})",
                $"True while SC is not in CANCEL (NOT LC {cancel}); a battery return can latch only then.");
            notes.Add($"Owner set: the fence is on only while SC (CH{FenceSwitchChannel}) is in FENCE ON; CANCEL " +
                      "clears the fence and battery latches until SC leaves CANCEL, then the checks run again. CANCEL " +
                      "does not stop a critical-voltage landing (NFR-R2).");
        }

        // ---------------------------------------------------------------- geofence (UC-12)

        var radius = (int)Math.Floor(fence.RadiusR);                  // d > 40.5 ⇔ d > 40 for whole metres
        var releaseRadius = (int)Math.Ceiling(fence.ReleaseRadius);  // d < 29.5 ⇔ d < 30
        var confirm = Milliseconds(fence.ConfirmTime);
        var activeText = guest
            ? "Always active in a guest set."
            : $"Active only while SC is in FENCE ON (LC {fenceOn}); otherwise cleared.";

        cli.Section($"{(guest ? "guest" : "owner")} fence: R {M(fence.RadiusR)}, H {M(fence.AltitudeH)}, " +
                    $"m {M(fence.ReleaseMarginM)}");
        var tooFar = cli.Logic(Always, GreaterThan, HomeDistance, Value(radius),
            $"home distance > {radius} m",
            $"Home distance greater than R = {M(fence.RadiusR)}.");
        var horizontalBreach = cli.Logic(Always, Delay, Lc(tooFar), Value(confirm),
            $"LC {tooFar} for {S(fence.ConfirmTime)}: horizontal breach",
            $"Horizontal breach confirmed: LC {tooFar} has been true for {S(fence.ConfirmTime)} (debounce, NFR-R6).");
        var nearEnough = cli.Logic(Always, LowerThan, HomeDistance, Value(releaseRadius),
            $"home distance < {releaseRadius} m",
            $"Home distance below R − m = {M(fence.ReleaseRadius)}: the release boundary.");
        var horizontalLatch = cli.Logic(fenceOn, Sticky, Lc(horizontalBreach), Lc(nearEnough),
            $"return latch: set by LC {horizontalBreach}, reset by LC {nearEnough}",
            $"Fence-return latch: set by the horizontal breach (LC {horizontalBreach}), reset inside R − m " +
            $"(LC {nearEnough}), where the guest gets control back in Easy mode (UC-12 steps 3–6). {activeText} " +
            "Cleared on disarm.");

        var tooHigh = cli.Logic(Always, GreaterThan, Altitude, Value(Cm(fence.AltitudeH)),
            $"altitude > {M(fence.AltitudeH)}",
            $"Altitude above home greater than H = {M(fence.AltitudeH)}.");
        var altitudeBreach = cli.Logic(Always, Delay, Lc(tooHigh), Value(confirm),
            $"LC {tooHigh} for {S(fence.ConfirmTime)}: altitude breach",
            $"Altitude breach confirmed: LC {tooHigh} has been true for {S(fence.ConfirmTime)} (debounce, NFR-R6).");
        var lowEnough = cli.Logic(Always, LowerThan, Altitude, Value(Cm(fence.ReleaseAltitude)),
            $"altitude < {M(fence.ReleaseAltitude)}",
            $"Altitude below H − m = {M(fence.ReleaseAltitude)}: the release boundary.");
        var altitudeLatch = cli.Logic(fenceOn, Sticky, Lc(altitudeBreach), Lc(lowEnough),
            $"descent latch: set by LC {altitudeBreach}, reset by LC {lowEnough}",
            $"Fence-descent latch: set by the altitude breach (LC {altitudeBreach}), reset below H − m (LC {lowEnough}) " +
            $"(UC-12 12.1). {activeText} Cleared on disarm.");

        // ---------------------------------------------------------------- battery return (UC-11)

        var usable = (int)Math.Round(battery.Threshold(0), MidpointRounding.AwayFromZero);
        var kMilli = (int)Math.Round(battery.ReturnCostK * 1000, MidpointRounding.AwayFromZero);
        var k = battery.ReturnCostK.ToString("0.###", CultureInfo.InvariantCulture);
        cli.Section($"battery RTH: T(d) = {usable} - {k} x d mAh");
        var scaled = cli.Logic(Always, Multiply, HomeDistance, Value(kMilli),
            $"home distance x {kMilli}",
            $"Home distance d [m] × 1000 k ({kMilli}); the Programming Framework calculates in integers.");
        var returnCost = cli.Logic(Always, Divide, Lc(scaled), Value(1000),
            $"return cost k x d [mAh] = LC {scaled} / 1000",
            $"Return cost k · d in mAh: LC {scaled} / 1000.");
        var demand = cli.Logic(Always, Add, MahDrawn, Lc(returnCost),
            $"mAh drawn + LC {returnCost}",
            $"Charge drawn [mAh] + return cost (LC {returnCost}).");
        var overThreshold = cli.Logic(Always, GreaterThan, Lc(demand), Value(usable),
            $"LC {demand} > {usable}: mAh drawn > T(d)",
            $"Charge drawn exceeds T(d) = C · (1 − r) − L − k · d = {usable} − {k} · d mAh " +
            $"(C {N(battery.NominalCapacityC)} mAh, r {N(battery.LandingReserveR * 100)} %, " +
            $"L {N(battery.LandingAllowanceL)} mAh).");
        var warning = cli.Logic(Always, Delay, Lc(overThreshold), Value(Milliseconds(battery.ConfirmTime)),
            $"LC {overThreshold} for {S(battery.ConfirmTime)}: warning",
            $"Low-battery warning: LC {overThreshold} has been true for {S(battery.ConfirmTime)} (debounce, " +
            "NFR-R6). Can drive the OSD message \"RTH LOW BATT\" of the base configuration.");
        var trigger = cli.Logic(Always, Delay, Lc(warning), Value(Milliseconds(battery.WarningTime)),
            $"LC {warning} for {S(battery.WarningTime)}: battery RTH",
            $"Battery return due: the warning (LC {warning}) has lasted {S(battery.WarningTime)} (UC-11 step 3).");
        var batteryLatch = cli.Logic(automaticAllowed, Sticky, Lc(trigger), None,
            $"battery latch: set by LC {trigger}",
            $"Battery latch: set by LC {trigger} and kept while the drone flies home, although T(d) grows again " +
            "as the distance shrinks. " +
            (guest
                ? "Never reset in flight in a guest set; cleared on disarm."
                : $"Cleared while SC is in CANCEL (LC {automaticAllowed} false) and on disarm."));

        // ---------------------------------------------------------------- critical voltage (UC-11 11.0.E1)

        var critical = Cm(battery.CriticalCellVoltage);
        cli.Section($"critical voltage: land in place below {N(battery.CriticalCellVoltage)} V");
        var measured = cli.Logic(Always, GreaterThan, CellVoltage, Value(MeasuredCellVoltage),
            "cell voltage measured (> 1.00 V)",
            "The cell voltage is measured (above 1.00 V); without a detected cell count INAV reports 0, which " +
            "must not count as a critical voltage.");
        var belowCritical = cli.Logic(Always, LowerThan, CellVoltage, Value(critical),
            $"cell voltage < {N(battery.CriticalCellVoltage)} V",
            $"Average cell voltage below the critical {N(battery.CriticalCellVoltage)} V (0.01 V units).");
        var criticalNow = cli.Logic(Always, And, Lc(measured), Lc(belowCritical),
            $"LC {measured} and LC {belowCritical}: critical",
            $"Critical voltage: LC {measured} AND LC {belowCritical}.");
        var criticalConfirmed = cli.Logic(Always, Delay, Lc(criticalNow), Value(Milliseconds(CriticalVoltageSeconds)),
            $"LC {criticalNow} for {S(CriticalVoltageSeconds)}",
            $"Critical voltage confirmed: LC {criticalNow} has been true for {S(CriticalVoltageSeconds)} (UC-11 11.0.E1).");
        var criticalLatch = cli.Logic(Always, Sticky, Lc(criticalConfirmed), None,
            $"landing latch: set by LC {criticalConfirmed}",
            $"Critical-landing latch: set by LC {criticalConfirmed}; nothing but disarming clears it (not even CANCEL: " +
            "NFR-R2 ranks it right after failsafe).");

        // ---------------------------------------------------------------- pilot landing button (UC-08)

        cli.Section($"landing button SE (CH{LandingButtonChannel})");
        var landingRequested = cli.Logic(Always, High, Rc(LandingButtonChannel), None,
            "SE: landing requested",
            $"SE (CH{LandingButtonChannel}) above 1666 us: the pilot requested a landing (UC-08); pressing SE again " +
            "cancels it (8.1).");

        // ---------------------------------------------------------------- arbitration (NFR-R2, RAD Figure 12)

        cli.Section($"return: SD (CH{RthSwitchChannel}) on RTH");
        var returnNeeded = cli.Logic(Always, Or, Lc(horizontalLatch), Lc(batteryLatch),
            $"LC {horizontalLatch} or LC {batteryLatch}: return needed",
            $"Automatic return needed: fence-return latch (LC {horizontalLatch}) OR battery latch (LC {batteryLatch}).");
        var landing = cli.Logic(Always, Or, Lc(criticalLatch), Lc(landingRequested),
            $"LC {criticalLatch} or LC {landingRequested}: landing",
            $"A landing outranks the automatic returns: critical-voltage landing (LC {criticalLatch}, NFR-R2 rank 2) " +
            $"OR the landing button (LC {landingRequested}, rank 3; UC-12 12.2).");
        var noLanding = cli.Logic(Always, Not, Lc(landing), None,
            $"no landing (not LC {landing})",
            $"No landing in progress (NOT LC {landing}).");
        var returning = cli.Logic(Always, And, Lc(returnNeeded), Lc(noLanding),
            $"LC {returnNeeded} and LC {noLanding}: return",
            $"Return: LC {returnNeeded} AND LC {noLanding}. The latches stay set, so the return resumes if the landing " +
            "is cancelled.");
        cli.Logic(returning, OverrideRcChannel, Value(RthSwitchChannel), Value(RthChannelValue),
            $"while LC {returning}: CH{RthSwitchChannel} = {RthChannelValue} (RTH)",
            $"While LC {returning} is true, RC channel {RthSwitchChannel} (switch SD) is held at {RthChannelValue} us, " +
            "which engages NAV RTH. When the latches end, the mode selected by the switches returns (Easy in the " +
            "guest profile).");
        cli.Logic(landing, OverrideRcChannel, Value(RthSwitchChannel), Value(RthOffValue),
            $"while LC {landing}: CH{RthSwitchChannel} = {RthOffValue} (no RTH)",
            $"While a landing is in progress (LC {landing}), SD (CH{RthSwitchChannel}) is held at {RthOffValue} us: the " +
            "landing ends any RTH, also one selected with the RTH switch. A failsafe still wins (NFR-R2 rank 1).");

        cli.Section("descent in place: Easy, throttle low");
        var noFailsafe = cli.Logic(Always, Not, IsFailsafe, None,
            "no failsafe",
            "No failsafe in progress (NOT \"is failsafe\": the failsafe phase is idle). During a failsafe the failsafe " +
            "procedure has control (NFR-R2 rank 1): the descents in place below release the sticks, the mode switch " +
            "and the throttle, so INAV's stick check sees all three sticks when the link returns " +
            "(failsafe_stick_threshold, UC-10 10.1). The latches stay set; a descent resumes once the pilot has " +
            "taken over.");
        var holdPosition = cli.Logic(noFailsafe, Or, Lc(altitudeLatch), Lc(criticalLatch),
            $"LC {altitudeLatch} or LC {criticalLatch}: hold position",
            $"Descend vertically and ignore the roll and pitch sticks: fence-descent latch (LC {altitudeLatch}, UC-12 " +
            $"12.1) OR critical-landing latch (LC {criticalLatch}, \"lands in place\"); only without a failsafe " +
            $"(LC {noFailsafe}).");
        cli.Logic(holdPosition, OverrideRcChannel, Value(RollChannel), Value(StickCentre),
            $"while LC {holdPosition}: roll = {StickCentre}",
            $"While LC {holdPosition} is true, the roll stick (INAV RC {RollChannel}) is centred: the drone holds its position.");
        cli.Logic(holdPosition, OverrideRcChannel, Value(PitchChannel), Value(StickCentre),
            $"while LC {holdPosition}: pitch = {StickCentre}",
            $"While LC {holdPosition} is true, the pitch stick (INAV RC {PitchChannel}) is centred: the drone holds its position.");
        var descend = cli.Logic(noFailsafe, Or, Lc(holdPosition), Lc(landingRequested),
            $"LC {holdPosition} or LC {landingRequested}: descend",
            $"Descend in place: LC {holdPosition} OR the landing button (LC {landingRequested}); only without a " +
            $"failsafe (LC {noFailsafe}). With the landing button the pilot may still correct the position with the " +
            "sticks (UC-08 step 4).");
        cli.Logic(descend, OverrideRcChannel, Value(ModeSwitchChannel), Value(EasyModeValue),
            $"while LC {descend}: CH{ModeSwitchChannel} = {EasyModeValue} (EASY)",
            $"While LC {descend} is true, RC channel {ModeSwitchChannel} (switch SB) is held at {EasyModeValue} us: Easy " +
            "mode with position and altitude hold, so a low throttle means a controlled descent.");
        var descendSafely = cli.Logic(Always, And, Lc(descend), IsAltitudeControl,
            $"LC {descend} and altitude hold active",
            $"LC {descend} AND the navigation holds the altitude. Only then is the throttle stick a climb-rate " +
            "command; in a mode without altitude hold a low throttle would stop the motors, so it is not overridden.");
        cli.Logic(descendSafely, OverrideRcChannel, Value(ThrottleChannel), Value(ThrottleLow),
            $"while LC {descendSafely}: throttle = {ThrottleLow} (descend)",
            $"While LC {descendSafely} is true, the throttle (INAV RC {ThrottleChannel}, receiver CH3 with AETR) is held " +
            $"at {ThrottleLow} us: the drone " +
            $"descends at the Easy climb-rate limit ({Ms(settings.EasyMaxClimbRate)}) until the fence-descent latch is " +
            "released or, when landing, until the landing detector disarms it on touchdown.");

        // ---------------------------------------------------------------- arming in Easy (SCN-01 step 4)

        cli.Section("arming with SB on EASY");
        var disarmed = cli.Logic(Always, Not, IsArmed, None,
            "not armed",
            "The drone is not armed (NOT \"is armed\").");
        cli.Logic(disarmed, OverrideRcChannel, Value(ModeSwitchChannel), Value(NormalModeValue),
            $"while LC {disarmed}: CH{ModeSwitchChannel} = {NormalModeValue} (NORMAL)",
            $"While disarmed, SB (CH{ModeSwitchChannel}) is held at {NormalModeValue} us (NORMAL): INAV 9.1 refuses to arm " +
            "while NAV POSHOLD is selected (navigation.c, \"NAV is already active\"), and Easy includes it. The pilot " +
            "arms with SB on EASY as usual; from the moment of arming SB selects Easy again. Placed last so that it " +
            "wins over the Easy override of a landing request on the ground.");

        cli.Save();

        notes.Add($"INAV 9.1 does not arm while NAV POSHOLD (part of Easy) is selected; the script holds SB in NORMAL " +
                  "while the drone is disarmed, so the pilot can arm with SB on EASY and Easy engages at arming.");
        notes.Add($"Assumed channel map: CH1–CH4 AETR (INAV's default rcmap; logic conditions address the sticks in " +
                  "INAV's order 1 roll, 2 pitch, 3 yaw, 4 throttle), " +
                  $"SB = CH{ModeSwitchChannel} with EASY at {EasyModeValue} us, " +
                  $"SC = CH{FenceSwitchChannel}, SD = CH{RthSwitchChannel} with NAV RTH at {RthChannelValue} us, " +
                  $"SE = CH{LandingButtonChannel}, high while a landing is requested. Check it against the EdgeTX models " +
                  "and the Modes tab on the bench before flight.");
        notes.Add($"The landing button, an altitude breach and a critical voltage make the drone descend in place in Easy " +
                  $"mode at the Easy climb-rate limit ({Ms(settings.EasyMaxClimbRate)}) all the way down" +
                  (settings.EasyMaxClimbRate <= settings.LandingSpeedLow
                      ? $", within the low landing speed of the set ({Ms(settings.LandingSpeedLow)}). "
                      : $"; INAV 9.1 cannot slow the last {M(settings.SlowdownAltitude)} of such a descent to " +
                        $"{Ms(settings.LandingSpeedLow)} (the landing speeds of the set apply to RTH landings). ") +
                  "The landing detector disarms the drone on touchdown (nav_disarm_on_landing). During a failsafe these " +
                  "descents pause and the failsafe procedure flies. Verify on the bench with propellers removed.");

        if (cli.NextSlot - firstSlot != LogicConditionCount(set.Type))
        {
            throw new InvalidOperationException("LogicConditionCount does not match the template.");
        }

        return new ScriptBody(cli.Lines, cli.Explanations, notes);
    }

    private static int Cm(double metres) => (int)Math.Round(metres * 100, MidpointRounding.AwayFromZero);

    private static int Whole(double value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);

    private static int Milliseconds(double seconds) => (int)Math.Round(seconds * 1000, MidpointRounding.AwayFromZero);

    private static string N(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    private static string M(double metres) => N(metres) + " m";

    private static string Ms(double speed) => N(speed) + " m/s";

    private static string S(double seconds) => seconds.ToString("0.0", CultureInfo.InvariantCulture) + " s";
}
