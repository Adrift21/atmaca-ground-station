using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities;

namespace Atmaca.GroundStation.Flights;

/// <summary>
/// A significant moment in a flight: arming, mode change, RTH start with reason, fence breach or release,
/// landing, disarm (RAD Table 40).
/// </summary>
public class FlightEvent : Entity<Guid>
{
    public Guid FlightId { get; private set; }

    /// <summary>Seconds since the start of the flight.</summary>
    public double Time { get; private set; }

    public FlightEventType Type { get; private set; }

    /// <summary>Detail such as the RTH reason ("FENCE") or the new mode.</summary>
    public string? Reason { get; private set; }

    public double? Latitude { get; private set; }

    public double? Longitude { get; private set; }

    protected FlightEvent()
    {
    }

    internal FlightEvent(Guid id, Guid flightId, double time, FlightEventType type, string? reason,
        double? latitude, double? longitude)
        : base(id)
    {
        FlightId = flightId;
        Time = time;
        Type = type;
        Reason = Check.Length(reason, nameof(reason), FlightEventConsts.MaxReasonLength);
        Latitude = latitude;
        Longitude = longitude;
    }
}
