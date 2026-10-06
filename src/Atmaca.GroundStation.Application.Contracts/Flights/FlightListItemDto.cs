using System;
using Atmaca.GroundStation.Pilots;

namespace Atmaca.GroundStation.Flights;

public class FlightListItemDto
{
    public Guid Id { get; set; }

    public int Number { get; set; }

    /// <summary>UTC.</summary>
    public DateTime StartTime { get; set; }

    public string? PilotName { get; set; }

    public PilotType? PilotType { get; set; }

    public string? BatteryLabel { get; set; }

    public TimeSpan Duration { get; set; }

    public double MaxDistance { get; set; }

    public string? TestSessionName { get; set; }

    public string? ParameterSetName { get; set; }

    public int? ParameterSetVersion { get; set; }

    public FlightResult OverallResult { get; set; }

    /// <summary>Demo data or a normalized CSV import; not counted for the success criteria by default.</summary>
    public bool IsSynthetic { get; set; }
}
