using System;
using System.Collections.Generic;
using System.Globalization;
using Atmaca.GroundStation.Pilots;
using static Atmaca.GroundStation.ParameterSets.SafetyParameterLimits;

namespace Atmaca.GroundStation.ParameterSets;

/// <param name="Field">Key from <see cref="SafetyParameterFields"/>.</param>
/// <param name="Message">Names the field, the allowed range and the violated rule (NFR-U6).</param>
public sealed record ParameterViolation(string Field, string Message);

/// <summary>
/// Range and cross-field rules of a safety parameter set (UC-23 step 7). Checked when a set is saved and again
/// before a script is generated (RAD Figure 7). Independent of the firmware version; the INAV template only maps
/// valid values. Pure, so it can be unit-tested.
/// </summary>
public static class SafetyParameterSetValidator
{
    public static IReadOnlyList<ParameterViolation> Validate(
        PilotType type,
        FenceRule fence,
        BatteryRthRule battery,
        ReturnSettings settings)
    {
        var violations = new List<ParameterViolation>();

        void Range(string field, string label, double value, double min, double max, string unit, string? note = null)
        {
            if (value < min || value > max || double.IsNaN(value))
            {
                violations.Add(new ParameterViolation(field,
                    $"{label} ({Format(value, unit)}) must be between {N(min)} and {Format(max, unit)}{note}."));
            }
        }

        // Guest geofence (UC-12)
        Range(SafetyParameterFields.RadiusR, "Fence radius R", fence.RadiusR, RadiusMin, RadiusMax, "m");
        Range(SafetyParameterFields.AltitudeH, "Fence altitude H", fence.AltitudeH, FenceAltitudeMin, FenceAltitudeMax, "m",
            " (SHGM limit)");
        if (fence.ReleaseMarginM < ReleaseMarginMin || fence.ReleaseMarginM > fence.RadiusR / 2)
        {
            violations.Add(new ParameterViolation(SafetyParameterFields.ReleaseMarginM,
                $"Release margin m ({Format(fence.ReleaseMarginM, "m")}) must be between {Format(ReleaseMarginMin, "m")} " +
                $"and R/2 ({N(fence.RadiusR)} / 2 = {Format(fence.RadiusR / 2, "m")})."));
        }

        Range(SafetyParameterFields.FenceConfirmTime, "Fence confirmation time", fence.ConfirmTime,
            FenceConfirmMin, FenceConfirmMax, "s");

        // Battery RTH (UC-11)
        Range(SafetyParameterFields.NominalCapacityC, "Nominal capacity C", battery.NominalCapacityC,
            CapacityMin, CapacityMax, "mAh");
        // Rounded: 0.4 · 100 is 40.00000000000001 in binary floating point.
        Range(SafetyParameterFields.LandingReservePercent, "Landing reserve r", Math.Round(battery.LandingReserveR * 100, 6),
            LandingReserveMin, LandingReserveMax, "%");
        Range(SafetyParameterFields.LandingAllowanceL, "Landing allowance L", battery.LandingAllowanceL,
            LandingAllowanceMin, LandingAllowanceMax, "mAh");
        Range(SafetyParameterFields.ReturnCostK, "Return cost k", battery.ReturnCostK, ReturnCostMin, ReturnCostMax, "mAh/m");
        Range(SafetyParameterFields.BatteryConfirmTime, "Battery confirmation time", battery.ConfirmTime,
            BatteryConfirmMin, BatteryConfirmMax, "s");
        Range(SafetyParameterFields.WarningTime, "Warning time", battery.WarningTime, WarningTimeMin, WarningTimeMax, "s");
        Range(SafetyParameterFields.CriticalCellVoltage, "Critical cell voltage", battery.CriticalCellVoltage,
            CriticalCellVoltageMin, CriticalCellVoltageMax, "V");
        var usable = battery.Threshold(0);
        if (usable <= 0)
        {
            violations.Add(new ParameterViolation(SafetyParameterFields.LandingAllowanceL,
                $"Landing allowance L ({Format(battery.LandingAllowanceL, "mAh")}) must be smaller than C · (1 − r) " +
                $"({N(battery.NominalCapacityC)} · {N(1 - battery.LandingReserveR)} = " +
                $"{Format(battery.NominalCapacityC * (1 - battery.LandingReserveR), "mAh")}), otherwise the battery " +
                "return would start at take-off."));
        }

        // Return and limits
        var globalMax = settings.GlobalMaxAltitude;
        Range(SafetyParameterFields.GlobalMaxAltitude, "Global max. altitude", globalMax,
            GlobalMaxAltitudeMin, GlobalMaxAltitudeMax, "m", " (SHGM)");

        if (settings.RthAltitude < RthAltitudeMin)
        {
            violations.Add(new ParameterViolation(SafetyParameterFields.RthAltitude,
                $"RTH altitude ({Format(settings.RthAltitude, "m")}) must be at least {Format(RthAltitudeMin, "m")}."));
        }
        else if (settings.RthAltitude > globalMax)
        {
            violations.Add(new ParameterViolation(SafetyParameterFields.RthAltitude,
                $"RTH altitude ({Format(settings.RthAltitude, "m")}) must not exceed the global max. altitude " +
                $"({Format(globalMax, "m")})."));
        }

        if (fence.AltitudeH > globalMax)
        {
            violations.Add(new ParameterViolation(SafetyParameterFields.AltitudeH,
                $"Fence altitude H ({Format(fence.AltitudeH, "m")}) must not exceed the global max. altitude " +
                $"({Format(globalMax, "m")})."));
        }

        var releaseAltitude = fence.ReleaseAltitude;
        if (settings.FenceReturnAltitude < FenceReturnAltitudeMin)
        {
            violations.Add(new ParameterViolation(SafetyParameterFields.FenceReturnAltitude,
                $"Fence-return altitude ({Format(settings.FenceReturnAltitude, "m")}) must be at least " +
                $"{Format(FenceReturnAltitudeMin, "m")}."));
        }
        else if (type == PilotType.Guest && settings.FenceReturnAltitude >= releaseAltitude)
        {
            // UC-12 PRE-2: the return must end below the release altitude, or the guest never gets control back.
            violations.Add(new ParameterViolation(SafetyParameterFields.FenceReturnAltitude,
                $"Fence-return altitude ({Format(settings.FenceReturnAltitude, "m")}) must be lower than H − m " +
                $"({N(fence.AltitudeH)} − {N(fence.ReleaseMarginM)} = {Format(releaseAltitude, "m")}) for a guest set."));
        }
        else if (settings.FenceReturnAltitude > globalMax)
        {
            violations.Add(new ParameterViolation(SafetyParameterFields.FenceReturnAltitude,
                $"Fence-return altitude ({Format(settings.FenceReturnAltitude, "m")}) must not exceed the global max. " +
                $"altitude ({Format(globalMax, "m")})."));
        }

        Range(SafetyParameterFields.TrackbackDistance, "Trackback distance", settings.TrackbackDistance,
            TrackbackMin, TrackbackMax, "m");
        Range(SafetyParameterFields.SlowdownAltitude, "Slowdown altitude", settings.SlowdownAltitude,
            SlowdownAltitudeMin, SlowdownAltitudeMax, "m");
        Range(SafetyParameterFields.LandingSpeedHigh, "Landing speed high", settings.LandingSpeedHigh,
            LandingSpeedHighMin, LandingSpeedHighMax, "m/s");
        Range(SafetyParameterFields.LandingSpeedLow, "Landing speed low", settings.LandingSpeedLow,
            LandingSpeedLowMin, LandingSpeedLowMax, "m/s");
        if (settings.LandingSpeedLow > settings.LandingSpeedHigh)
        {
            violations.Add(new ParameterViolation(SafetyParameterFields.LandingSpeedLow,
                $"Landing speed low ({Format(settings.LandingSpeedLow, "m/s")}) must not exceed the landing speed high " +
                $"({Format(settings.LandingSpeedHigh, "m/s")})."));
        }

        Range(SafetyParameterFields.FailsafeMinDistance, "Failsafe min. distance", settings.FailsafeMinDistance,
            FailsafeMinDistanceMin, FailsafeMinDistanceMax, "m");
        Range(SafetyParameterFields.EasyMaxSpeed, "Easy max. speed", settings.EasyMaxSpeed,
            EasyMaxSpeedMin, EasyMaxSpeedMax, "m/s");
        Range(SafetyParameterFields.EasyMaxClimbRate, "Easy max. climb rate", settings.EasyMaxClimbRate,
            EasyMaxClimbRateMin, EasyMaxClimbRateMax, "m/s");
        if (type == PilotType.Guest && settings.EasyMaxClimbRate >= EasyMaxClimbRateMin &&
            settings.EasyMaxClimbRate > settings.LandingSpeedLow)
        {
            // INAV 9.1 has no landing mode: the landing button and the critical-voltage landing descend in Easy mode
            // at the Easy climb rate all the way down, so for a guest it must not exceed the final landing speed (UC-08).
            violations.Add(new ParameterViolation(SafetyParameterFields.EasyMaxClimbRate,
                $"Easy max. climb rate ({Format(settings.EasyMaxClimbRate, "m/s")}) must not exceed the landing speed " +
                $"low ({Format(settings.LandingSpeedLow, "m/s")}) for a guest set: a landing in place descends at the " +
                "Easy climb rate down to the ground."));
        }

        return violations;
    }

    private static string N(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    private static string Format(double value, string unit) => unit == "%" ? $"{N(value)} %" : $"{N(value)} {unit}";
}
