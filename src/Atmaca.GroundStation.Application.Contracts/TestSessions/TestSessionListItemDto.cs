using System;

namespace Atmaca.GroundStation.TestSessions;

public class TestSessionListItemDto
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    /// <summary>UTC.</summary>
    public DateTime Date { get; set; }

    public string Field { get; set; } = string.Empty;

    public string? Objectives { get; set; }

    public TestSessionStatus Status { get; set; }

    public int FlightCount { get; set; }
}
