using System;
using Atmaca.GroundStation.Analysis.Metrics;

namespace Atmaca.GroundStation.Analysis.Series;

/// <summary>
/// Statistics of a time range of a flight (UC-20 alternative 20.2 "Inspect a time range"), from every sample in the
/// range, not from the downsampled display series.
/// </summary>
/// <param name="Start">Log time of the first sample in the range.</param>
/// <param name="End">Log time of the last sample in the range.</param>
/// <param name="DistanceTravelled">Horizontal path length in metres.</param>
/// <param name="MaxDistance">Largest horizontal distance from home in metres.</param>
/// <param name="ChargeUsed">mAh drawn between the first and the last sample.</param>
public sealed record SegmentStatistics(
    double Start,
    double End,
    int SampleCount,
    double DistanceTravelled,
    double MaxDistance,
    double MinAltitude,
    double MaxAltitude,
    double MeanAltitude,
    double MaxGroundSpeed,
    double MeanGroundSpeed,
    double MinVoltage,
    double MaxCurrent,
    double MeanCurrent,
    double ChargeUsed)
{
    public double Duration => End - Start;

    /// <summary>Samples with <paramref name="from"/> ≤ time ≤ <paramref name="to"/> (log time); null if there are none.</summary>
    public static SegmentStatistics? Calculate(FlightTrack track, double from, double to)
    {
        if (to < from)
        {
            (from, to) = (to, from);
        }

        int? first = null, last = null;
        double distance = 0, maxDistance = 0, minAltitude = double.MaxValue, maxAltitude = double.MinValue;
        double sumAltitude = 0, maxSpeed = 0, sumSpeed = 0, minVoltage = double.MaxValue, maxCurrent = 0, sumCurrent = 0;
        for (var i = 0; i < track.Count; i++)
        {
            var s = track[i];
            if (s.Time < from || s.Time > to)
            {
                continue;
            }

            if (last != null)
            {
                distance += Math.Sqrt(Math.Pow(track.X(i) - track.X(last.Value), 2) + Math.Pow(track.Y(i) - track.Y(last.Value), 2));
            }

            first ??= i;
            last = i;
            maxDistance = Math.Max(maxDistance, track.Distance(i));
            minAltitude = Math.Min(minAltitude, s.Altitude);
            maxAltitude = Math.Max(maxAltitude, s.Altitude);
            sumAltitude += s.Altitude;
            maxSpeed = Math.Max(maxSpeed, s.GroundSpeed);
            sumSpeed += s.GroundSpeed;
            minVoltage = Math.Min(minVoltage, s.Voltage);
            maxCurrent = Math.Max(maxCurrent, s.Current);
            sumCurrent += s.Current;
        }

        if (first == null)
        {
            return null;
        }

        var n = last!.Value - first.Value + 1;
        return new SegmentStatistics(
            track[first.Value].Time,
            track[last.Value].Time,
            n,
            distance,
            maxDistance,
            minAltitude,
            maxAltitude,
            sumAltitude / n,
            maxSpeed,
            sumSpeed / n,
            minVoltage,
            maxCurrent,
            sumCurrent / n,
            Math.Max(0, track[last.Value].MahDrawn - track[first.Value].MahDrawn));
    }
}
