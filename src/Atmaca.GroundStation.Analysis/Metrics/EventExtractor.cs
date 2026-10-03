using System.Collections.Generic;
using Atmaca.GroundStation.Flights;

namespace Atmaca.GroundStation.Analysis.Metrics;

/// <summary>The event kinds of tools/metrics_ref.py → events().</summary>
public enum TrackEventKind
{
    Arm,
    ModeChange,
    RthStart,
    LinkLost,
    Failsafe,
    Disarm
}

/// <param name="Time">Log time in seconds (same time base as the samples).</param>
/// <param name="Detail">New mode ("EASY"), RTH reason ("FENCE") or a short text.</param>
/// <param name="SampleIndex">Sample of the track at which the event happened (for its position).</param>
public sealed record TrackEvent(TrackEventKind Kind, double Time, string Detail, int SampleIndex);

/// <summary>Port of tools/metrics_ref.py → events().</summary>
public static class EventExtractor
{
    public static IReadOnlyList<TrackEvent> Extract(FlightTrack track)
    {
        var events = new List<TrackEvent> { new(TrackEventKind.Arm, track[0].Time, string.Empty, 0) };
        for (var i = 1; i < track.Count; i++)
        {
            var previous = track[i - 1];
            var sample = track[i];
            if (sample.FlightMode != previous.FlightMode)
            {
                events.Add(new TrackEvent(TrackEventKind.ModeChange, sample.Time, ModeName(sample.FlightMode), i));
                if (sample.FlightMode == FlightMode.Rth)
                {
                    var reason = sample.RthReason == RthReason.None ? RthReason.Pilot : sample.RthReason;
                    events.Add(new TrackEvent(TrackEventKind.RthStart, sample.Time, ReasonName(reason), i));
                }
            }

            if (previous.RcLinkOk && !sample.RcLinkOk)
            {
                events.Add(new TrackEvent(TrackEventKind.LinkLost, sample.Time, string.Empty, i));
            }

            if (!previous.Failsafe && sample.Failsafe)
            {
                events.Add(new TrackEvent(TrackEventKind.Failsafe, sample.Time, string.Empty, i));
            }

            if (previous.Armed && !sample.Armed)
            {
                events.Add(new TrackEvent(TrackEventKind.Disarm, sample.Time, string.Empty, i));
            }
        }

        return events;
    }

    /// <summary>Mode names of the normalized format ("EASY", "RTH", …).</summary>
    public static string ModeName(FlightMode mode) => mode.ToString().ToUpperInvariant();

    /// <summary>Reason names of the normalized format ("FENCE", "BATTERY", …).</summary>
    public static string ReasonName(RthReason reason) => reason == RthReason.None ? string.Empty : reason.ToString().ToUpperInvariant();
}
