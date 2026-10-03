using System;
using System.Collections.Generic;
using System.Linq;
using Atmaca.GroundStation.Analysis.Flights;
using Atmaca.GroundStation.Analysis.Geo;

namespace Atmaca.GroundStation.Analysis.Metrics;

/// <summary>
/// The samples of one flight with their position relative to home (the first sample), as prepared by
/// tools/metrics_ref.py → load(): x east, y north, d horizontal distance, all in metres.
/// </summary>
public sealed class FlightTrack
{
    private readonly double[] _x;
    private readonly double[] _y;
    private readonly double[] _d;

    public FlightTrack(IReadOnlyList<NormalizedSample> samples)
    {
        if (samples.Count == 0)
        {
            throw new ArgumentException("A flight needs at least one sample.", nameof(samples));
        }

        Samples = samples;
        var home = new LocalProjection(samples[0].Latitude, samples[0].Longitude);
        _x = new double[samples.Count];
        _y = new double[samples.Count];
        _d = new double[samples.Count];
        for (var i = 0; i < samples.Count; i++)
        {
            (_x[i], _y[i]) = home.ToLocal(samples[i].Latitude, samples[i].Longitude);
            _d[i] = Math.Sqrt(_x[i] * _x[i] + _y[i] * _y[i]);
        }
    }

    public static FlightTrack Of(IReadOnlyList<NormalizedSample> log, FlightSegment segment) =>
        new(log.Skip(segment.Start).Take(segment.Count).ToList());

    public IReadOnlyList<NormalizedSample> Samples { get; }

    public int Count => Samples.Count;

    public NormalizedSample this[int index] => Samples[index];

    public double X(int index) => _x[index];

    public double Y(int index) => _y[index];

    /// <summary>Horizontal distance from home in metres.</summary>
    public double Distance(int index) => _d[index];

    /// <summary>Index of the sample whose time is closest to <paramref name="time"/> (first one on a tie).</summary>
    public int IndexClosestTo(double time)
    {
        var best = 0;
        for (var i = 1; i < Count; i++)
        {
            if (Math.Abs(Samples[i].Time - time) < Math.Abs(Samples[best].Time - time))
            {
                best = i;
            }
        }

        return best;
    }
}
