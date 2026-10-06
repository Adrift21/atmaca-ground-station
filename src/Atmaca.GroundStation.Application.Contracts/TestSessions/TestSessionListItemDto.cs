using System;
using System.Collections.Generic;

namespace Atmaca.GroundStation.TestSessions;

public class TestSessionListItemDto
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    /// <summary>UTC.</summary>
    public DateTime Date { get; set; }

    public string Field { get; set; } = string.Empty;

    /// <summary>Success criteria named by the objectives, in order ("SC-6", "SC-7").</summary>
    public List<string> CriterionIds { get; set; } = [];

    /// <summary>Objectives that name no success criterion.</summary>
    public int FreeTaskCount { get; set; }

    /// <summary>22.0.E1: wind above the test limit.</summary>
    public bool WindAboveLimit { get; set; }

    /// <summary>Demo data; its assessments do not count for the success criteria by default.</summary>
    public bool IsSynthetic { get; set; }

    public TestSessionStatus Status { get; set; }

    public int FlightCount { get; set; }
}
