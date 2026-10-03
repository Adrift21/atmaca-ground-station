using System;
using System.Collections.Generic;
using Atmaca.GroundStation.Analysis.Geo;
using Atmaca.GroundStation.Flights;

namespace Atmaca.GroundStation.Analysis.Metrics;

/// <summary>Builds small 10 Hz tracks for cases the synthetic flights do not cover.</summary>
public sealed class TrackBuilder
{
    public static readonly NormalizedSample Home = new()
    {
        Time = 0,
        Armed = true,
        Latitude = 41.17,
        Longitude = 29.6,
        FlightMode = FlightMode.Easy,
        RcLinkOk = true,
        GpsSats = 14
    };

    private readonly List<NormalizedSample> _samples = [Home];

    /// <summary>Adds <paramref name="count"/> samples, each made from the previous one 0.1 s later.</summary>
    public TrackBuilder Then(int count, Func<NormalizedSample, NormalizedSample> step)
    {
        for (var i = 0; i < count; i++)
        {
            var last = _samples[^1];
            _samples.Add(step(last) with { Time = Math.Round(last.Time + 0.1, 1) });
        }

        return this;
    }

    public TrackBuilder Then(Func<NormalizedSample, NormalizedSample> step) => Then(1, step);

    public FlightTrack Build() => new(_samples);

    public static NormalizedSample North(NormalizedSample sample, double metres) =>
        sample with { Latitude = sample.Latitude + metres / LocalProjection.MetresPerDegreeLatitude };
}
