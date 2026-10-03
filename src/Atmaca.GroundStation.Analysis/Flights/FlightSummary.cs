using System;
using System.Collections.Generic;
using Atmaca.GroundStation.Analysis.Geo;

namespace Atmaca.GroundStation.Analysis.Flights;

/// <param name="StartTime">Log time of the arming sample in seconds.</param>
/// <param name="EndTime">Log time of the last sample of the flight in seconds.</param>
/// <param name="HomeLatitude">Position at arming (RAD Table 40 "HomePoint").</param>
/// <param name="HomeLongitude">Position at arming.</param>
/// <param name="MaxDistance">Largest horizontal distance from home in metres.</param>
/// <param name="MaxAltitude">Largest altitude above home in metres.</param>
/// <param name="ConsumedMah">Charge drawn between arming and the end of the flight.</param>
public sealed record FlightSummary(
    double StartTime,
    double EndTime,
    double HomeLatitude,
    double HomeLongitude,
    double MaxDistance,
    double MaxAltitude,
    double ConsumedMah)
{
    public TimeSpan Duration => TimeSpan.FromSeconds(EndTime - StartTime);
}

public static class FlightSummaryCalculator
{
    public static FlightSummary Calculate(IReadOnlyList<NormalizedSample> samples, FlightSegment segment)
    {
        if (segment.Count <= 0)
        {
            throw new ArgumentException("The flight has no samples.", nameof(segment));
        }

        var first = samples[segment.Start];
        var last = samples[segment.End - 1];
        var home = new LocalProjection(first.Latitude, first.Longitude);

        var maxDistance = 0.0;
        var maxAltitude = double.MinValue;
        for (var i = segment.Start; i < segment.End; i++)
        {
            var sample = samples[i];
            maxDistance = Math.Max(maxDistance, home.DistanceTo(sample.Latitude, sample.Longitude));
            maxAltitude = Math.Max(maxAltitude, sample.Altitude);
        }

        return new FlightSummary(
            first.Time,
            last.Time,
            first.Latitude,
            first.Longitude,
            maxDistance,
            maxAltitude,
            Math.Max(0, last.MahDrawn - first.MahDrawn));
    }
}
