using System;
using System.Collections.Generic;
using Atmaca.GroundStation.Flights;

namespace Atmaca.GroundStation.Dashboard;

public class DashboardDto
{
    /// <summary>Flights whose log is Analyzed or AnalyzedWithWarnings.</summary>
    public int FlightsAnalysed { get; set; }

    /// <summary>Flights that started during the last 7 days.</summary>
    public int FlightsLastSevenDays { get; set; }

    public TimeSpan TotalFlightTime { get; set; }

    public int CompletedSessionCount { get; set; }

    public NextSessionDto? NextSession { get; set; }

    public List<FlightListItemDto> RecentFlights { get; set; } = [];
}

public class NextSessionDto
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    /// <summary>UTC.</summary>
    public DateTime Date { get; set; }

    public string Field { get; set; } = string.Empty;
}
