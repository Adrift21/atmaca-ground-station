using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Atmaca.GroundStation.Flights;
using Atmaca.GroundStation.Metrics;

namespace Atmaca.GroundStation.Analysis.Metrics;

/// <param name="Radius">R in metres.</param>
/// <param name="Altitude">H in metres.</param>
/// <param name="ConfirmTime">Seconds outside R before a breach is confirmed.</param>
/// <param name="Mandatory">
/// The fence is always on (guest sets), so every confirmed breach must end in a fence RTH. Otherwise the pilot may
/// have switched it off, and a breach without a fence RTH is not evaluated.
/// </param>
public sealed record FenceSettings(double Radius, double Altitude, double ConfirmTime, bool Mandatory);

/// <param name="Capacity">C in mAh.</param>
/// <param name="LandingReserve">r as a fraction (0.20).</param>
/// <param name="LandingAllowance">L in mAh.</param>
/// <param name="ReturnCost">k in mAh/m.</param>
/// <param name="WarningTime">Seconds between the trigger and the start of the battery RTH.</param>
public sealed record BatterySettings(
    double Capacity,
    double LandingReserve,
    double LandingAllowance,
    double ReturnCost,
    double WarningTime);

/// <param name="Fence">From the parameter set flown; null when the flight has none.</param>
/// <param name="Battery">From the parameter set flown; null when the flight has none.</param>
/// <param name="PackCapacity">Nominal capacity of the battery flown (mAh); otherwise the set's C is used.</param>
public sealed record EvaluationSettings(
    FenceSettings? Fence = null,
    BatterySettings? Battery = null,
    double? PackCapacity = null)
{
    public static EvaluationSettings None { get; } = new();
}

/// <param name="Time">Log time in seconds.</param>
/// <param name="SampleIndex">Sample of the track that gives the position of the event.</param>
public sealed record EvaluatedEvent(FlightEventType Type, double Time, string? Reason, int SampleIndex);

public sealed record MetricResult(MetricDefinition Definition, double Value, double? Threshold, bool? Passed)
{
    /// <summary>Evaluates the value against the default threshold of the success criterion.</summary>
    public static MetricResult Of(MetricDefinition definition, double value)
    {
        var threshold = definition.DefaultThreshold;
        return new MetricResult(definition, value, threshold,
            threshold.HasValue ? definition.IsMet(value, threshold.Value) : null);
    }
}

public enum FindingSeverity
{
    /// <summary>Part of the flight could not be evaluated.</summary>
    Warning,

    /// <summary>A safety function did not work, without a metric to show it.</summary>
    Failure
}

public sealed record EvaluationFinding(FindingSeverity Severity, string Message);

public sealed record FlightEvaluation(
    IReadOnlyList<EvaluatedEvent> Events,
    IReadOnlyList<MetricResult> Metrics,
    IReadOnlyList<EvaluationFinding> Findings)
{
    /// <param name="incompleteData">The log lost frames, so values may be missing or wrong.</param>
    public FlightResult OverallResult(bool incompleteData)
    {
        if (Metrics.Any(m => m.Passed == false) || Findings.Any(f => f.Severity == FindingSeverity.Failure))
        {
            return FlightResult.Fail;
        }

        if (incompleteData || Findings.Count > 0)
        {
            return FlightResult.Warnings;
        }

        return Metrics.Any(m => m.Passed != null) ? FlightResult.Pass : FlightResult.NotEvaluated;
    }
}

/// <summary>
/// Events and metrics of one flight (UC-19): the functions of <see cref="FlightMetrics"/> applied where the flight
/// tested the criterion, against the parameter set that was flown. Pure, no database access (CLAUDE.md rule 2).
/// </summary>
public static class FlightEvaluator
{
    public static FlightEvaluation Evaluate(FlightTrack track, EvaluationSettings settings)
    {
        var raw = EventExtractor.Extract(track);
        var events = Timeline(track, raw).ToList();
        var metrics = new List<MetricResult>();
        var findings = new List<EvaluationFinding>();
        var start = track[0].Time;
        string At(double time) => Seconds(time - start);

        // SC-2: the longest hover of the flight.
        var hover = FlightMetrics.HoverDrift(track).OrderByDescending(h => h.Duration).FirstOrDefault();
        if (hover != null)
        {
            metrics.Add(MetricResult.Of(MetricDefinitions.HoverDriftRms, hover.Rms));
            metrics.Add(MetricResult.Of(MetricDefinitions.HoverDriftMax, hover.Max));
            metrics.Add(MetricResult.Of(MetricDefinitions.AltitudeHoldRms, hover.AltitudeRms));
            metrics.Add(MetricResult.Of(MetricDefinitions.HoverSegmentDuration, hover.Duration));
        }

        // SC-6
        var fenceRth = FirstRth(raw, RthReason.Fence);
        if (settings.Fence is { } fenceSettings)
        {
            var fence = FlightMetrics.Fence(track, fenceSettings.Radius, fenceSettings.ConfirmTime, fenceSettings.Altitude);
            if (fence != null && (fence.RthStart != null || fenceSettings.Mandatory))
            {
                var index = track.IndexClosestTo(fence.Confirmed);
                events.Add(new EvaluatedEvent(FlightEventType.FenceBreach, fence.Confirmed,
                    $"{Metres(track.Distance(index))} from home, R = {Metres(fenceSettings.Radius)}", index));

                if (fence.Response is { } response)
                {
                    metrics.Add(MetricResult.Of(MetricDefinitions.FenceResponse, response));
                }
                else
                {
                    findings.Add(new EvaluationFinding(FindingSeverity.Failure,
                        $"The fence breach confirmed at {At(fence.Confirmed)} was not followed by a fence RTH."));
                }

                metrics.Add(MetricResult.Of(MetricDefinitions.FenceOvershootHorizontal, fence.OvershootHorizontal));
                metrics.Add(MetricResult.Of(MetricDefinitions.FenceOvershootVertical, fence.OvershootVertical!.Value));
            }
            else if (fenceRth != null)
            {
                findings.Add(new EvaluationFinding(FindingSeverity.Warning,
                    $"A fence RTH started at {At(fenceRth.Time)}, but the track shows no breach of " +
                    $"R = {Metres(fenceSettings.Radius)} confirmed for {Seconds(fenceSettings.ConfirmTime)} before it; " +
                    "check that the parameter set of the flight is the one loaded on the drone."));
            }
        }
        else if (fenceRth != null)
        {
            findings.Add(NoParameterSet("A fence RTH", At(fenceRth.Time), "the fence response (SC-6)"));
        }

        // SC-5
        var batteryRth = FirstRth(raw, RthReason.Battery);
        if (batteryRth != null)
        {
            if (settings.Battery is { } battery)
            {
                var result = FlightMetrics.BatteryRth(track, battery.Capacity, battery.LandingReserve,
                    battery.LandingAllowance, battery.ReturnCost, battery.WarningTime)!;
                metrics.Add(MetricResult.Of(MetricDefinitions.BatteryThresholdError, result.ThresholdError));
            }
            else
            {
                findings.Add(NoParameterSet("A battery RTH", At(batteryRth.Time), "the battery threshold (SC-5)"));
            }
        }

        var capacity = settings.PackCapacity ?? settings.Battery?.Capacity;
        if (capacity is > 0)
        {
            var remaining = capacity.Value - track[track.Count - 1].MahDrawn;
            metrics.Add(MetricResult.Of(MetricDefinitions.RemainingCapacity, remaining / capacity.Value * 100));
        }

        // SC-3: only a landing flown by the RTH is expected at home.
        if (EndsWithRthLanding(track))
        {
            metrics.Add(MetricResult.Of(MetricDefinitions.LandingError, FlightMetrics.LandingError(track)));
        }

        // SC-4
        var failsafe = FlightMetrics.Failsafe(track);
        if (failsafe != null)
        {
            metrics.Add(MetricResult.Of(MetricDefinitions.FailsafeResponse, failsafe.Response));
        }

        // UC-23 23.1: k with the distance and charge it was computed from (shown by "Suggest k").
        var returnLeg = FlightMetrics.ReturnLeg(track);
        if (returnLeg != null)
        {
            metrics.Add(MetricResult.Of(MetricDefinitions.ReturnCost, returnLeg.Cost));
            metrics.Add(MetricResult.Of(MetricDefinitions.ReturnDistance, returnLeg.Distance));
            metrics.Add(MetricResult.Of(MetricDefinitions.ReturnCharge, returnLeg.Charge));
        }

        metrics.Add(MetricResult.Of(MetricDefinitions.ChargeUsed,
            Math.Max(0, track[track.Count - 1].MahDrawn - track[0].MahDrawn)));

        return new FlightEvaluation(events.OrderBy(e => e.Time).ToList(), metrics, findings);
    }

    /// <summary>
    /// The events of metrics_ref.events() as shown on the flight's timeline: an RTH appears once, as RTH start with
    /// its reason; leaving a fence RTH in EASY is the fence release; leaving an automatic RTH otherwise means the
    /// pilot took over.
    /// </summary>
    private static IEnumerable<EvaluatedEvent> Timeline(FlightTrack track, IReadOnlyList<TrackEvent> raw)
    {
        foreach (var e in raw)
        {
            switch (e.Kind)
            {
                case TrackEventKind.Arm:
                    yield return new EvaluatedEvent(FlightEventType.Arm, e.Time, null, e.SampleIndex);
                    break;
                case TrackEventKind.RthStart:
                    yield return new EvaluatedEvent(FlightEventType.RthStart, e.Time, e.Detail, e.SampleIndex);
                    break;
                case TrackEventKind.LinkLost:
                    yield return new EvaluatedEvent(FlightEventType.LinkLost, e.Time, null, e.SampleIndex);
                    break;
                case TrackEventKind.Failsafe:
                    yield return new EvaluatedEvent(FlightEventType.Failsafe, e.Time, null, e.SampleIndex);
                    break;
                case TrackEventKind.Disarm:
                    yield return new EvaluatedEvent(FlightEventType.Disarm, e.Time, null, e.SampleIndex);
                    break;
                case TrackEventKind.ModeChange:
                    var modeChange = ModeChange(track, e);
                    if (modeChange != null)
                    {
                        yield return modeChange;
                    }

                    break;
            }
        }
    }

    private static EvaluatedEvent? ModeChange(FlightTrack track, TrackEvent e)
    {
        var mode = track[e.SampleIndex].FlightMode;
        var previous = track[e.SampleIndex - 1];
        switch (mode)
        {
            case FlightMode.Rth:
                return null; // reported as RthStart
            case FlightMode.Land:
                return new EvaluatedEvent(FlightEventType.Landing, e.Time, null, e.SampleIndex);
        }

        if (previous.FlightMode == FlightMode.Rth)
        {
            if (previous.RthReason == RthReason.Fence && mode == FlightMode.Easy)
            {
                return new EvaluatedEvent(FlightEventType.FenceRelease, e.Time,
                    $"{Metres(track.Distance(e.SampleIndex))} from home", e.SampleIndex);
            }

            if (previous.RthReason is RthReason.Fence or RthReason.Battery or RthReason.Failsafe)
            {
                return new EvaluatedEvent(FlightEventType.Override, e.Time, e.Detail, e.SampleIndex);
            }
        }

        return new EvaluatedEvent(FlightEventType.ModeChange, e.Time, e.Detail, e.SampleIndex);
    }

    /// <summary>The drone was in RTH when it touched down (possibly after switching from RTH to LAND).</summary>
    private static bool EndsWithRthLanding(FlightTrack track)
    {
        var i = track.Count - 1;
        while (i >= 0 && !track[i].Armed)
        {
            i--;
        }

        while (i >= 0 && track[i].FlightMode == FlightMode.Land)
        {
            i--;
        }

        return i >= 0 && track[i].FlightMode == FlightMode.Rth;
    }

    private static TrackEvent? FirstRth(IReadOnlyList<TrackEvent> events, RthReason reason) =>
        events.FirstOrDefault(e => e.Kind == TrackEventKind.RthStart && e.Detail == EventExtractor.ReasonName(reason));

    private static EvaluationFinding NoParameterSet(string what, string at, string metric) =>
        new(FindingSeverity.Warning,
            $"{what} started at {at}, but the flight has no safety parameter set, so {metric} was not evaluated.");

    private static string Seconds(double value) => value.ToString("0.0 's'", CultureInfo.InvariantCulture);

    private static string Metres(double value) => value.ToString("0 'm'", CultureInfo.InvariantCulture);
}
