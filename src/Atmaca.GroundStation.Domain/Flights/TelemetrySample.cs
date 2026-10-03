using System;
using System.Linq.Expressions;
using Atmaca.GroundStation.Analysis;
using Volo.Abp.Domain.Entities;

namespace Atmaca.GroundStation.Flights;

/// <summary>
/// One normalized 10 Hz sample of a flight (columns of samples/*.csv, see tools/synthlog.py → COLUMNS).
/// Key: (FlightId, Index). Stored in bulk and never loaded through the <see cref="FlightLog"/> aggregate.
/// </summary>
public class TelemetrySample : Entity
{
    public Guid FlightId { get; private set; }

    /// <summary>0-based position of the sample within the flight.</summary>
    public int Index { get; private set; }

    /// <summary>Seconds since the start of the log (<c>time_s</c>).</summary>
    public double Time { get; private set; }

    public bool Armed { get; init; }

    public double Latitude { get; init; }

    public double Longitude { get; init; }

    /// <summary>Altitude above home in metres.</summary>
    public double Altitude { get; init; }

    /// <summary>Ground speed in m/s.</summary>
    public double GroundSpeed { get; init; }

    /// <summary>Battery voltage in V.</summary>
    public double Voltage { get; init; }

    /// <summary>Current in A.</summary>
    public double Current { get; init; }

    public double MahDrawn { get; init; }

    public FlightMode FlightMode { get; init; }

    public RthReason RthReason { get; init; }

    public bool Failsafe { get; init; }

    public bool RcLinkOk { get; init; }

    public bool SticksCentered { get; init; }

    public int GpsSats { get; init; }

    protected TelemetrySample()
    {
    }

    public TelemetrySample(Guid flightId, int index, double time)
    {
        FlightId = flightId;
        Index = index;
        Time = time;
    }

    /// <summary>
    /// The sample in the format of the analysis library (metrics, statistics, display series). An expression, so a
    /// query can project to it without tracking thousands of entities.
    /// </summary>
    public static Expression<Func<TelemetrySample, NormalizedSample>> ToNormalizedSample { get; } = s => new NormalizedSample
    {
        Time = s.Time,
        Armed = s.Armed,
        Latitude = s.Latitude,
        Longitude = s.Longitude,
        Altitude = s.Altitude,
        GroundSpeed = s.GroundSpeed,
        Voltage = s.Voltage,
        Current = s.Current,
        MahDrawn = s.MahDrawn,
        FlightMode = s.FlightMode,
        RthReason = s.RthReason,
        Failsafe = s.Failsafe,
        RcLinkOk = s.RcLinkOk,
        SticksCentered = s.SticksCentered,
        GpsSats = s.GpsSats
    };

    public override object[] GetKeys()
    {
        return [FlightId, Index];
    }
}
