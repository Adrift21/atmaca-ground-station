using System.Collections.Generic;
using System.Linq;

namespace Atmaca.GroundStation.SuccessCriteria;

public enum CriterionEvaluation
{
    /// <summary>From the metrics of analysed flights (or the analysis itself, SC-9).</summary>
    Measured = 0,

    /// <summary>Judged by the team in a test session (bench or switch tests, not visible in a log).</summary>
    Assessed = 1
}

public enum CriterionState
{
    Open = 0,
    Pass = 1,
    Fail = 2
}

/// <param name="Id">"SC-2".</param>
/// <param name="Title">Short name used in lists.</param>
/// <param name="Target">Acceptance threshold in short (RAD Table 1).</param>
/// <param name="Trials">Number of trials the criterion asks for (1 when it is a single measurement).</param>
/// <param name="RequiredPasses">Trials out of <paramref name="Trials"/> that must pass.</param>
public sealed record SuccessCriterion(
    string Id,
    string Title,
    string Target,
    bool Mandatory,
    CriterionEvaluation Evaluation,
    int Trials = 1,
    int RequiredPasses = 1);

/// <summary>
/// The success criteria of the project that the ground station tracks (RAD Table 1). SC-12 (documentation) is not
/// a property of the system and is not tracked here.
/// </summary>
public static class SuccessCriteriaCatalog
{
    public static readonly SuccessCriterion FlightReadiness = new("SC-1", "Flight readiness",
        "5 consecutive flights in Easy, Normal and Sport without unplanned landing or fault", true, CriterionEvaluation.Assessed);

    public static readonly SuccessCriterion PositionHold = new("SC-2", "Position hold drift",
        "60 s hover: ≤ 1.5 m RMS, ≤ 3 m max, altitude ≤ 1 m RMS", true, CriterionEvaluation.Measured);

    public static readonly SuccessCriterion RthOnCommand = new("SC-3", "RTH landing accuracy",
        "≥ 4 of 5 RTH trials from ≥ 100 m land ≤ 3 m from take-off", true, CriterionEvaluation.Measured, 5, 4);

    public static readonly SuccessCriterion FailsafeRth = new("SC-4", "Failsafe RTH",
        "3 trials from ≥ 50 m: RTH ≤ 2 s after link loss, landing ≤ 5 m from home", true, CriterionEvaluation.Measured, 3, 3);

    public static readonly SuccessCriterion BatteryRth = new("SC-5", "Battery RTH",
        "3 trials: trigger within ±50 mAh of T(d), ≥ 20 % left", true, CriterionEvaluation.Measured, 3, 3);

    public static readonly SuccessCriterion GuestGeofence = new("SC-6", "Guest geofence",
        "5 breaches: return ≤ 1 s, overshoot ≤ 15 m / ≤ 5 m, control returned", true, CriterionEvaluation.Measured, 5, 5);

    public static readonly SuccessCriterion GuestProfileLock = new("SC-7", "Guest profile lock",
        "No switch combination selects Normal/Sport or disables the fence", true, CriterionEvaluation.Assessed);

    public static readonly SuccessCriterion Endurance = new("SC-8", "Endurance (Easy)",
        "≥ 10 min in Easy mode, landing with ≥ 20 % left", true, CriterionEvaluation.Measured);

    public static readonly SuccessCriterion LogAnalysis = new("SC-9", "Log analysis",
        "10-minute log decoded and analysed in ≤ 60 s", true, CriterionEvaluation.Measured);

    public static readonly SuccessCriterion ConfigurationGeneration = new("SC-10", "Configuration generation",
        "Script accepted by the INAV CLI; test flight shows the set's limits", true, CriterionEvaluation.Assessed);

    public static readonly SuccessCriterion ComparisonAndExport = new("SC-11", "Comparison and export",
        "Two flights side by side; flight report as PDF", false, CriterionEvaluation.Assessed);

    public static IReadOnlyList<SuccessCriterion> All { get; } =
    [
        FlightReadiness, PositionHold, RthOnCommand, FailsafeRth, BatteryRth, GuestGeofence, GuestProfileLock,
        Endurance, LogAnalysis, ConfigurationGeneration, ComparisonAndExport
    ];

    public static SuccessCriterion? Find(string? id) => All.FirstOrDefault(c => c.Id == id);
}
