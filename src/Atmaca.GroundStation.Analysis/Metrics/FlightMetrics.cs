using System;
using System.Collections.Generic;
using System.Linq;
using Atmaca.GroundStation.Flights;

namespace Atmaca.GroundStation.Analysis.Metrics;

/// <param name="Start">Log time of the first sample of the segment (the hold point).</param>
/// <param name="End">Log time of the last sample of the segment.</param>
/// <param name="Rms">RMS horizontal distance from the hold point after the settling time, metres.</param>
/// <param name="Max">Maximum horizontal distance after the settling time, metres.</param>
/// <param name="AltitudeRms">RMS altitude difference from the hold point, metres.</param>
public sealed record HoverDriftResult(double Start, double End, double Rms, double Max, double AltitudeRms)
{
    public double Duration => End - Start;
}

/// <param name="FirstExceed">First time of the episode with distance &gt; R.</param>
/// <param name="Confirmed">FirstExceed + confirmation time.</param>
/// <param name="RthStart">First fence RTH after the first exceedance, if any.</param>
/// <param name="Response">RthStart − Confirmed (SC-6, ≤ 1 s).</param>
/// <param name="OvershootHorizontal">Maximum distance in the episode − R (SC-6, ≤ 15 m).</param>
/// <param name="Release">Return to EASY after the fence RTH, if any.</param>
/// <param name="OvershootVertical">max(0, maximum altitude in the episode − H) when H is given (SC-6, ≤ 5 m).</param>
public sealed record FenceResult(
    double FirstExceed,
    double Confirmed,
    double? RthStart,
    double? Response,
    double OvershootHorizontal,
    double? Release,
    double? OvershootVertical);

public sealed record BatteryRthResult(
    double RthStart,
    double TriggerTime,
    double TriggerMah,
    double ThresholdMah,
    double ThresholdError,
    double RemainingMah,
    double LandingError);

public sealed record FailsafeResult(
    double LinkLost,
    double RthStart,
    double Response,
    double? LinkRestored,
    double? ControlRegained);

/// <summary>
/// The flight metrics of RAD UC-19 and the success criteria SC-2 … SC-6. Port of tools/metrics_ref.py, which is the
/// specification: same rules, same tolerances (1e-9 on time comparisons). Pure functions over a track.
/// </summary>
public static class FlightMetrics
{
    private const double Epsilon = 1e-9;

    /// <summary>metrics_ref.hover_segments: EASY, sticks centred and armed for at least <paramref name="minLength"/> s.</summary>
    public static IReadOnlyList<(int Start, int End)> HoverSegments(FlightTrack track, double minLength = 20.0)
    {
        var segments = new List<(int, int)>();
        int? start = null;
        for (var i = 0; i < track.Count; i++)
        {
            var s = track[i];
            var ok = s.FlightMode == FlightMode.Easy && s.SticksCentered && s.Armed;
            if (ok && start == null)
            {
                start = i;
            }

            if ((!ok || i == track.Count - 1) && start != null)
            {
                var end = ok ? i + 1 : i;
                if (track[end - 1].Time - track[start.Value].Time >= minLength)
                {
                    segments.Add((start.Value, end));
                }

                start = null;
            }
        }

        return segments;
    }

    /// <summary>
    /// metrics_ref.hover_drift (SC-2): hold point = position at segment start; evaluated from start + settle to the end.
    /// </summary>
    public static IReadOnlyList<HoverDriftResult> HoverDrift(FlightTrack track, double settle = 2.0)
    {
        var results = new List<HoverDriftResult>();
        foreach (var (a, b) in HoverSegments(track))
        {
            var hold = track[a];
            double sumDistance = 0, sumAltitude = 0, max = 0;
            var n = 0;
            for (var i = a; i < b; i++)
            {
                if (track[i].Time < hold.Time + settle - Epsilon)
                {
                    continue;
                }

                var dx = track.X(i) - track.X(a);
                var dy = track.Y(i) - track.Y(a);
                var distance = Math.Sqrt(dx * dx + dy * dy);
                var altitude = track[i].Altitude - hold.Altitude;
                sumDistance += distance * distance;
                sumAltitude += altitude * altitude;
                max = Math.Max(max, distance);
                n++;
            }

            if (n == 0)
            {
                continue; // only possible with settle > minLength
            }

            results.Add(new HoverDriftResult(hold.Time, track[b - 1].Time,
                Math.Sqrt(sumDistance / n), max, Math.Sqrt(sumAltitude / n)));
        }

        return results;
    }

    /// <summary>metrics_ref.fence (SC-6). Null when the drone never left the radius R.</summary>
    public static FenceResult? Fence(FlightTrack track, double radius, double confirm = 1.0, double? altitude = null)
    {
        double? firstExceed = null;
        for (var i = 0; i < track.Count; i++)
        {
            if (track.Distance(i) > radius)
            {
                firstExceed ??= track[i].Time;
                if (track[i].Time - firstExceed.Value >= confirm - Epsilon)
                {
                    break;
                }
            }
            else
            {
                firstExceed = null;
            }
        }

        if (firstExceed == null)
        {
            return null;
        }

        var confirmed = firstExceed.Value + confirm;
        var events = EventExtractor.Extract(track);
        var rth = events.FirstOrDefault(e => e.Kind == TrackEventKind.RthStart && e.Detail == "FENCE" && e.Time >= firstExceed.Value)?.Time;
        var release = rth == null
            ? null
            : events.FirstOrDefault(e => e.Kind == TrackEventKind.ModeChange && e.Detail == "EASY" && e.Time > rth)?.Time;

        var episodeEnd = release ?? track[track.Count - 1].Time;
        double maxDistance = double.MinValue, maxAltitude = double.MinValue;
        for (var i = 0; i < track.Count; i++)
        {
            if (track[i].Time >= firstExceed.Value && track[i].Time <= episodeEnd)
            {
                maxDistance = Math.Max(maxDistance, track.Distance(i));
                maxAltitude = Math.Max(maxAltitude, track[i].Altitude);
            }
        }

        return new FenceResult(
            firstExceed.Value,
            confirmed,
            rth,
            rth - confirmed,
            maxDistance - radius,
            release,
            altitude == null ? null : Math.Max(0.0, maxAltitude - altitude.Value));
    }

    /// <summary>
    /// metrics_ref.battery_rth (SC-5): trigger = battery-RTH start − warning time; error = mAh − T(d) at the trigger.
    /// Null without a battery RTH. <paramref name="landingReserve"/> r is a fraction (0.20).
    /// </summary>
    public static BatteryRthResult? BatteryRth(FlightTrack track, double capacity, double landingReserve,
        double landingAllowance, double returnCost, double warning = 5.0)
    {
        var rth = First(EventExtractor.Extract(track), TrackEventKind.RthStart, "BATTERY");
        if (rth == null)
        {
            return null;
        }

        var trigger = track.IndexClosestTo(rth.Value - warning);
        var threshold = capacity * (1 - landingReserve) - landingAllowance - returnCost * track.Distance(trigger);
        var triggerMah = track[trigger].MahDrawn;

        return new BatteryRthResult(
            rth.Value,
            track[trigger].Time,
            triggerMah,
            threshold,
            triggerMah - threshold,
            capacity - track[track.Count - 1].MahDrawn,
            LandingError(track));
    }

    /// <summary>SC-3: horizontal distance between home and the last armed position, metres.</summary>
    public static double LandingError(FlightTrack track)
    {
        for (var i = track.Count - 1; i >= 0; i--)
        {
            if (track[i].Armed)
            {
                return track.Distance(i);
            }
        }

        return track.Distance(track.Count - 1);
    }

    /// <summary>
    /// metrics_ref.return_cost: charge used between the end of the RTH climb and the start of the descent, divided by
    /// the horizontal distance at the end of the climb (mAh/m). Null if the RTH has no such phases.
    /// </summary>
    public static double? ReturnCost(FlightTrack track) => ReturnLeg(track)?.Cost;

    /// <summary>
    /// The horizontal return leg of the first RTH (metrics_ref.return_cost): the distance from home at the end of the
    /// climb and the charge used until the descent starts. Null if the RTH has no such phases.
    /// </summary>
    public static ReturnLegResult? ReturnLeg(FlightTrack track)
    {
        var rth = First(EventExtractor.Extract(track), TrackEventKind.RthStart, detail: null);
        if (rth == null)
        {
            return null;
        }

        var segment = Enumerable.Range(0, track.Count)
            .Where(i => track[i].Time >= rth.Value && track[i].FlightMode == FlightMode.Rth)
            .ToList();
        var climbEnd = segment.Cast<int?>().FirstOrDefault(i => track[i!.Value].GroundSpeed > 1.0);
        if (climbEnd == null)
        {
            return null;
        }

        var after = segment.Where(i => track[i].Time > track[climbEnd.Value].Time).ToList();
        int? descent = null;
        for (var j = 1; j < after.Count; j++)
        {
            if (track[after[j]].Altitude < track[after[j - 1]].Altitude - 0.05)
            {
                descent = after[j];
                break;
            }
        }

        // The reference raises ZeroDivisionError for an RTH that starts at home; there is no return leg to measure.
        if (descent == null || track.Distance(climbEnd.Value) <= 0)
        {
            return null;
        }

        return new ReturnLegResult(track.Distance(climbEnd.Value),
            track[descent.Value].MahDrawn - track[climbEnd.Value].MahDrawn);
    }

    /// <summary>
    /// metrics_ref.estimate_k (UC-23 alternative 23.1): median of the return costs, only with at least
    /// <paramref name="minimumFlights"/> flights; otherwise Median is null and Count tells how many there were.
    /// </summary>
    public static (double? Median, int Count) EstimateReturnCost(IEnumerable<double?> returnCosts, int minimumFlights = 3)
    {
        // Python's "if k" also drops 0.0.
        var values = returnCosts.Where(k => k is not null and not 0.0).Select(k => k!.Value).OrderBy(k => k).ToList();
        if (values.Count < minimumFlights)
        {
            return (null, values.Count);
        }

        var middle = values.Count / 2;
        var median = values.Count % 2 == 1 ? values[middle] : (values[middle - 1] + values[middle]) / 2;
        return (median, values.Count);
    }

    /// <summary>metrics_ref.failsafe (SC-4): response = failsafe-RTH start − link loss. Null without both.</summary>
    public static FailsafeResult? Failsafe(FlightTrack track)
    {
        var events = EventExtractor.Extract(track);
        var lost = First(events, TrackEventKind.LinkLost, detail: null);
        var rth = First(events, TrackEventKind.RthStart, "FAILSAFE");
        if (lost == null || rth == null)
        {
            return null;
        }

        double? regained = null, restored = null;
        for (var i = 0; i < track.Count; i++)
        {
            var s = track[i];
            if (s.Time <= rth.Value)
            {
                continue;
            }

            if (regained == null && s.FlightMode is not (FlightMode.Rth or FlightMode.Land))
            {
                regained = s.Time;
            }

            if (restored == null && s.RcLinkOk)
            {
                restored = s.Time;
            }
        }

        return new FailsafeResult(lost.Value, rth.Value, rth.Value - lost.Value, restored, regained);
    }

    private static double? First(IReadOnlyList<TrackEvent> events, TrackEventKind kind, string? detail) =>
        events.FirstOrDefault(e => e.Kind == kind && (detail == null || e.Detail == detail))?.Time;
}
