using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Atmaca.GroundStation.Metrics;
using Atmaca.GroundStation.TestSessions;

namespace Atmaca.GroundStation.SuccessCriteria;

public sealed record MetricEvidence(double Value, bool? Passed);

/// <summary>An analysed flight whose results are comparable with the criteria (not from a windy session, 22.0.E1).</summary>
/// <param name="PilotRthStartDistance">Distance from home in metres where an RTH started by the pilot began, if any.</param>
/// <param name="LinkLossDistance">Distance from home in metres where the RC link was lost, if it was.</param>
/// <param name="HasFenceRelease">The fence released the drone, i.e. control was returned (SC-6).</param>
/// <param name="LeftEasyMode">The pilot switched to Normal or Sport during the flight.</param>
public sealed record FlightEvidence(
    int Number,
    DateTime StartTime,
    TimeSpan Duration,
    IReadOnlyDictionary<string, MetricEvidence> Metrics,
    double? PilotRthStartDistance,
    double? LinkLossDistance,
    bool HasFenceRelease,
    bool LeftEasyMode);

/// <param name="RecordedTime">Total duration of the flights in the log.</param>
/// <param name="AnalysisDuration">Time from the start of decoding to the end of the analysis.</param>
public sealed record LogEvidence(string FileName, DateTime UploadedAt, TimeSpan RecordedTime, TimeSpan? AnalysisDuration);

/// <summary>An objective of a completed test session that names a success criterion.</summary>
public sealed record AssessmentEvidence(string CriterionId, TestObjectiveResult Result, DateTime SessionDate,
    Guid SessionId, string SessionName);

/// <param name="Summary">The latest measured value or assessment, in words.</param>
/// <param name="Trials">Trials considered (at most <see cref="SuccessCriterion.Trials"/>).</param>
public sealed record CriterionStatus(
    SuccessCriterion Criterion,
    CriterionState State,
    string Summary,
    int Trials,
    int PassedTrials,
    int? EvidenceFlightNumber = null,
    Guid? EvidenceSessionId = null);

/// <summary>
/// Status of every success criterion (RAD Table 1, dashboard Figure 17). Measured criteria use the metrics of the
/// latest trials: a criterion with N trials passes when at least the required number of the latest N trials pass,
/// fails as soon as that can no longer be reached, and is open before. Assessed criteria use the latest objective
/// marked in a completed test session. Pure, so it can be unit-tested.
/// </summary>
public static class SuccessCriterionEvaluator
{
    private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

    public static IReadOnlyList<CriterionStatus> Evaluate(
        IEnumerable<FlightEvidence> flights,
        IEnumerable<LogEvidence> logs,
        IEnumerable<AssessmentEvidence> assessments)
    {
        var newestFirst = flights.OrderByDescending(f => f.StartTime).ToList();
        var assessmentList = assessments.ToList();

        return SuccessCriteriaCatalog.All.Select(criterion => criterion.Id switch
        {
            "SC-2" => PositionHold(newestFirst),
            "SC-3" => Trials(criterion, newestFirst,
                f => f.PilotRthStartDistance >= 100 && f.Metrics.ContainsKey(MetricNames.LandingError),
                f => Passed(f, MetricNames.LandingError),
                f => $"{N1(f.Metrics[MetricNames.LandingError].Value)} m from take-off"),
            "SC-4" => Trials(criterion, newestFirst,
                f => f.LinkLossDistance >= 50 && f.Metrics.ContainsKey(MetricNames.FailsafeResponse),
                f => Passed(f, MetricNames.FailsafeResponse) &&
                     (!f.Metrics.TryGetValue(MetricNames.LandingError, out var landing) || landing.Value <= 5),
                f => $"response {N1(f.Metrics[MetricNames.FailsafeResponse].Value)} s"),
            "SC-5" => Trials(criterion, newestFirst,
                f => f.Metrics.ContainsKey(MetricNames.BatteryThresholdError),
                f => Passed(f, MetricNames.BatteryThresholdError) && Passed(f, MetricNames.RemainingCapacity),
                f => $"error {N0(f.Metrics[MetricNames.BatteryThresholdError].Value)} mAh" +
                     (f.Metrics.TryGetValue(MetricNames.RemainingCapacity, out var left) ? $", {N0(left.Value)} % left" : "")),
            "SC-6" => Trials(criterion, newestFirst,
                f => f.Metrics.ContainsKey(MetricNames.FenceResponse),
                f => Passed(f, MetricNames.FenceResponse) && Passed(f, MetricNames.FenceOvershootHorizontal) &&
                     Passed(f, MetricNames.FenceOvershootVertical) && f.HasFenceRelease,
                f => $"response {N1(f.Metrics[MetricNames.FenceResponse].Value)} s, overshoot " +
                     $"{N1(Value(f, MetricNames.FenceOvershootHorizontal))} / {N1(Value(f, MetricNames.FenceOvershootVertical))} m"),
            "SC-8" => Endurance(newestFirst),
            "SC-9" => LogAnalysis(logs),
            _ => Assessed(criterion, assessmentList)
        }).ToList();
    }

    /// <summary>SC-2: the latest hover of at least 60 s with centred sticks.</summary>
    private static CriterionStatus PositionHold(IReadOnlyList<FlightEvidence> flights)
    {
        var criterion = SuccessCriteriaCatalog.PositionHold;
        var trial = flights.FirstOrDefault(f =>
            f.Metrics.TryGetValue(MetricNames.HoverSegmentDuration, out var duration) && duration.Value >= 60 &&
            f.Metrics.ContainsKey(MetricNames.HoverDriftRms) && f.Metrics.ContainsKey(MetricNames.HoverDriftMax) &&
            f.Metrics.ContainsKey(MetricNames.AltitudeHoldRms));
        if (trial == null)
        {
            return new CriterionStatus(criterion, CriterionState.Open, "No 60 s hover measured yet", 0, 0);
        }

        var passed = Passed(trial, MetricNames.HoverDriftRms) && Passed(trial, MetricNames.HoverDriftMax) &&
                     Passed(trial, MetricNames.AltitudeHoldRms);
        return new CriterionStatus(criterion, passed ? CriterionState.Pass : CriterionState.Fail,
            $"{N1(Value(trial, MetricNames.HoverDriftRms))} m RMS · {N1(Value(trial, MetricNames.HoverDriftMax))} m max · " +
            $"altitude {N1(Value(trial, MetricNames.AltitudeHoldRms))} m RMS (#{trial.Number})",
            1, passed ? 1 : 0, trial.Number);
    }

    /// <summary>SC-8: the latest flight of at least 10 min that stayed in Easy mode and knows its remaining charge.</summary>
    private static CriterionStatus Endurance(IReadOnlyList<FlightEvidence> flights)
    {
        var criterion = SuccessCriteriaCatalog.Endurance;
        var trial = flights.FirstOrDefault(f => f.Duration >= TimeSpan.FromMinutes(10) && !f.LeftEasyMode &&
                                                f.Metrics.ContainsKey(MetricNames.RemainingCapacity));
        if (trial == null)
        {
            return new CriterionStatus(criterion, CriterionState.Open, "No 10-minute Easy flight with a known battery yet", 0, 0);
        }

        var passed = Passed(trial, MetricNames.RemainingCapacity);
        return new CriterionStatus(criterion, passed ? CriterionState.Pass : CriterionState.Fail,
            $"{(int)trial.Duration.TotalMinutes} min {trial.Duration.Seconds:00} s, " +
            $"{N0(Value(trial, MetricNames.RemainingCapacity))} % left (#{trial.Number})",
            1, passed ? 1 : 0, trial.Number);
    }

    /// <summary>SC-9: the latest log of at least 10 minutes whose analysis time was measured.</summary>
    private static CriterionStatus LogAnalysis(IEnumerable<LogEvidence> logs)
    {
        var criterion = SuccessCriteriaCatalog.LogAnalysis;
        var trial = logs
            .Where(l => l.RecordedTime >= TimeSpan.FromMinutes(10) && l.AnalysisDuration != null)
            .MaxBy(l => l.UploadedAt);
        if (trial == null)
        {
            return new CriterionStatus(criterion, CriterionState.Open, "No 10-minute log analysed yet", 0, 0);
        }

        var passed = trial.AnalysisDuration <= TimeSpan.FromSeconds(60);
        return new CriterionStatus(criterion, passed ? CriterionState.Pass : CriterionState.Fail,
            $"{N1(trial.RecordedTime.TotalMinutes)} min log analysed in {N1(trial.AnalysisDuration!.Value.TotalSeconds)} s " +
            $"({trial.FileName})", 1, passed ? 1 : 0);
    }

    private static CriterionStatus Trials(SuccessCriterion criterion, IReadOnlyList<FlightEvidence> flights,
        Func<FlightEvidence, bool> isTrial, Func<FlightEvidence, bool> passed, Func<FlightEvidence, string> detail)
    {
        var trials = flights.Where(isTrial).Take(criterion.Trials).ToList();
        if (trials.Count == 0)
        {
            return new CriterionStatus(criterion, CriterionState.Open, $"0 of {criterion.Trials} trials done", 0, 0);
        }

        var passes = trials.Count(passed);
        var failures = trials.Count - passes;
        var state = failures > criterion.Trials - criterion.RequiredPasses ? CriterionState.Fail
            : trials.Count < criterion.Trials ? CriterionState.Open
            : CriterionState.Pass;
        var latest = trials[0];
        var count = state == CriterionState.Open
            ? $"{trials.Count} of {criterion.Trials} trials done, {passes} passed"
            : $"{passes} of {trials.Count} trials passed";
        return new CriterionStatus(criterion, state, $"{count} · last: {detail(latest)} (#{latest.Number})",
            trials.Count, passes, latest.Number);
    }

    private static CriterionStatus Assessed(SuccessCriterion criterion, IEnumerable<AssessmentEvidence> assessments)
    {
        var latest = assessments
            .Where(a => a.CriterionId == criterion.Id && a.Result != TestObjectiveResult.Open)
            .MaxBy(a => a.SessionDate);
        if (latest == null)
        {
            return new CriterionStatus(criterion, CriterionState.Open, "Not assessed in a completed session yet", 0, 0);
        }

        var passed = latest.Result == TestObjectiveResult.Passed;
        return new CriterionStatus(criterion, passed ? CriterionState.Pass : CriterionState.Fail,
            $"{(passed ? "Passed" : "Failed")} in {latest.SessionName}", 1, passed ? 1 : 0,
            EvidenceSessionId: latest.SessionId);
    }

    private static bool Passed(FlightEvidence flight, string metric) =>
        flight.Metrics.TryGetValue(metric, out var value) && value.Passed == true;

    private static double Value(FlightEvidence flight, string metric) =>
        flight.Metrics.TryGetValue(metric, out var value) ? value.Value : double.NaN;

    private static string N0(double value) => value.ToString("0", Culture);

    private static string N1(double value) => value.ToString("0.0", Culture);
}
