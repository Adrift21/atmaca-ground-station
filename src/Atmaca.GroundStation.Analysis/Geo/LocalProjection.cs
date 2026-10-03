using System;

namespace Atmaca.GroundStation.Analysis.Geo;

/// <summary>
/// Equirectangular projection around a reference point (home), as in tools/metrics_ref.py → load():
/// x = Δlon · 111 320 · cos(lat₀), y = Δlat · 111 320. Accurate to centimetres within a few kilometres.
/// </summary>
public sealed class LocalProjection
{
    public const double MetresPerDegreeLatitude = 111_320.0;

    private readonly double _latitude0;
    private readonly double _longitude0;
    private readonly double _metresPerDegreeLongitude;

    public LocalProjection(double latitude0, double longitude0)
    {
        _latitude0 = latitude0;
        _longitude0 = longitude0;
        _metresPerDegreeLongitude = MetresPerDegreeLatitude * Math.Cos(latitude0 * Math.PI / 180.0);
    }

    /// <summary>Metres east (X) and north (Y) of the reference point.</summary>
    public (double X, double Y) ToLocal(double latitude, double longitude)
    {
        return ((longitude - _longitude0) * _metresPerDegreeLongitude, (latitude - _latitude0) * MetresPerDegreeLatitude);
    }

    /// <summary>Horizontal distance from the reference point in metres.</summary>
    public double DistanceTo(double latitude, double longitude)
    {
        var (x, y) = ToLocal(latitude, longitude);
        return Math.Sqrt(x * x + y * y);
    }
}
