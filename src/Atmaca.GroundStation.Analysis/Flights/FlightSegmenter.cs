using System.Collections.Generic;

namespace Atmaca.GroundStation.Analysis.Flights;

/// <summary>Samples [Start, End) of one flight within a log.</summary>
public readonly record struct FlightSegment(int Start, int End)
{
    public int Count => End - Start;
}

/// <summary>
/// One flight per arming (RAD 3.4.2: "one log may contain several flights, one per arming").
/// </summary>
public static class FlightSegmenter
{
    /// <summary>
    /// A flight starts at the sample where the drone becomes armed and ends with the first disarmed sample after it
    /// (kept for the disarm event and the remaining charge). Disarmed samples before the first arming or between
    /// flights (bench time on the ground) belong to no flight.
    /// </summary>
    public static IReadOnlyList<FlightSegment> Split(IReadOnlyList<NormalizedSample> samples)
    {
        var segments = new List<FlightSegment>();
        var i = 0;
        while (i < samples.Count)
        {
            if (!samples[i].Armed)
            {
                i++;
                continue;
            }

            var start = i;
            while (i < samples.Count && samples[i].Armed)
            {
                i++;
            }

            var end = i < samples.Count ? i + 1 : i;
            segments.Add(new FlightSegment(start, end));
            i = end;
        }

        return segments;
    }
}
