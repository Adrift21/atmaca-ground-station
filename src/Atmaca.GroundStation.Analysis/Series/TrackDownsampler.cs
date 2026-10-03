using System;
using System.Collections.Generic;
using System.Linq;
using Atmaca.GroundStation.Analysis.Metrics;

namespace Atmaca.GroundStation.Analysis.Series;

/// <summary>
/// Chooses the samples drawn on the analysis page (NFR-P5: up to 50,000 samples render within 3 s). The map and all
/// charts use the same samples, so one index links the time cursor to a position. Metrics always use every sample.
/// </summary>
public static class TrackDownsampler
{
    /// <summary>
    /// Every k-th sample so that about <paramref name="maxPoints"/> remain, plus the samples that must be exact on
    /// screen: first and last, both sides of every mode change and of the disarm (path colours, touchdown), the
    /// highest and lowest altitude, the farthest distance and the samples in <paramref name="keep"/> (events).
    /// </summary>
    /// <returns>Sample indices in ascending order.</returns>
    public static IReadOnlyList<int> Select(FlightTrack track, int maxPoints, IEnumerable<int>? keep = null)
    {
        if (maxPoints < 2)
        {
            throw new ArgumentOutOfRangeException(nameof(maxPoints), maxPoints, "At least two points are needed.");
        }

        if (track.Count <= maxPoints)
        {
            return Enumerable.Range(0, track.Count).ToList();
        }

        var stride = (int)Math.Ceiling(track.Count / (double)maxPoints);
        var selected = new SortedSet<int> { track.Count - 1 };
        for (var i = 0; i < track.Count; i += stride)
        {
            selected.Add(i);
        }

        int highest = 0, lowest = 0, farthest = 0;
        for (var i = 1; i < track.Count; i++)
        {
            if (track[i].FlightMode != track[i - 1].FlightMode || track[i].Armed != track[i - 1].Armed)
            {
                selected.Add(i - 1);
                selected.Add(i);
            }

            if (track[i].Altitude > track[highest].Altitude)
            {
                highest = i;
            }

            if (track[i].Altitude < track[lowest].Altitude)
            {
                lowest = i;
            }

            if (track.Distance(i) > track.Distance(farthest))
            {
                farthest = i;
            }
        }

        selected.UnionWith([highest, lowest, farthest]);
        foreach (var index in keep ?? [])
        {
            if (index >= 0 && index < track.Count)
            {
                selected.Add(index);
            }
        }

        return selected.ToList();
    }
}
