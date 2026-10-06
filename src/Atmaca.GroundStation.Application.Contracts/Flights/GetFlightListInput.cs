using System;
using Volo.Abp.Application.Dtos;

namespace Atmaca.GroundStation.Flights;

/// <summary>Filters of the Flights page; the list is ordered by start time, newest first.</summary>
public class GetFlightListInput : PagedResultRequestDto
{
    public Guid? PilotId { get; set; }

    public Guid? TestSessionId { get; set; }

    public FlightResult? Result { get; set; }

    /// <summary>Inclusive lower bound of the start time (UTC).</summary>
    public DateTime? From { get; set; }

    /// <summary>Exclusive upper bound of the start time (UTC).</summary>
    public DateTime? To { get; set; }

    /// <summary>Leave out synthetic flights (demo data, normalized CSV imports).</summary>
    public bool ExcludeSynthetic { get; set; }
}
