using Atmaca.GroundStation.Flights;

namespace Atmaca.GroundStation.Analysis;

/// <summary>
/// One row of the normalized sample format (samples/*.csv, columns in tools/synthlog.py → COLUMNS).
/// Every parser produces this format; the metric engine only consumes it.
/// </summary>
public sealed record NormalizedSample
{
    /// <summary>Seconds since the start of the log (<c>time_s</c>).</summary>
    public double Time { get; init; }

    public bool Armed { get; init; }

    public double Latitude { get; init; }

    public double Longitude { get; init; }

    /// <summary>Altitude above home in metres (<c>alt_m</c>).</summary>
    public double Altitude { get; init; }

    /// <summary>m/s.</summary>
    public double GroundSpeed { get; init; }

    /// <summary>Battery voltage in V.</summary>
    public double Voltage { get; init; }

    /// <summary>Current in A.</summary>
    public double Current { get; init; }

    /// <summary>Charge drawn since power-up in mAh.</summary>
    public double MahDrawn { get; init; }

    public FlightMode FlightMode { get; init; }

    public RthReason RthReason { get; init; }

    public bool Failsafe { get; init; }

    public bool RcLinkOk { get; init; }

    public bool SticksCentered { get; init; }

    public int GpsSats { get; init; }
}
