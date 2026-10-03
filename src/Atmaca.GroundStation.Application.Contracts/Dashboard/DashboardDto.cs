using System;
using System.Collections.Generic;
using Atmaca.GroundStation.SuccessCriteria;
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

    /// <summary>Every tracked success criterion with its status and latest value (RAD Figure 17).</summary>
    public List<CriterionStatusDto> Criteria { get; set; } = [];

    public int MandatoryPassed { get; set; }

    public int MandatoryTotal { get; set; }

    /// <summary>IDs of the mandatory criteria that are not passed yet, in order.</summary>
    public List<string> MandatoryNotPassed { get; set; } = [];
}

public class CriterionStatusDto
{
    public string Id { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string Target { get; set; } = string.Empty;

    public bool Mandatory { get; set; }

    public CriterionEvaluation Evaluation { get; set; }

    public CriterionState State { get; set; }

    /// <summary>Latest measured value or assessment.</summary>
    public string Summary { get; set; } = string.Empty;

    /// <summary>Flight that shows the latest value (one click to its analysis, NFR-U5).</summary>
    public int? EvidenceFlightNumber { get; set; }

    public Guid? EvidenceSessionId { get; set; }
}

public class NextSessionDto
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    /// <summary>UTC.</summary>
    public DateTime Date { get; set; }

    public string Field { get; set; } = string.Empty;
}
