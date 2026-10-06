using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Atmaca.GroundStation.Flights;
using Atmaca.GroundStation.Pilots;

namespace Atmaca.GroundStation.TestSessions;

public class TestSessionDto
{
    public Guid Id { get; set; }

    public string Name { get; set; } = null!;

    /// <summary>Start, UTC.</summary>
    public DateTime Date { get; set; }

    /// <summary>End, UTC.</summary>
    public DateTime? EndTime { get; set; }

    public string Field { get; set; } = null!;

    /// <summary>Mean wind in km/h.</summary>
    public double? WindSpeed { get; set; }

    public double? WindGust { get; set; }

    public double? Temperature { get; set; }

    /// <summary>22.0.E1: the metrics of this session are not comparable with the success criteria.</summary>
    public bool WindAboveLimit { get; set; }

    /// <summary>Demo data; its assessments do not count for the success criteria by default.</summary>
    public bool IsSynthetic { get; set; }

    public double WindLimit { get; set; }

    public string? Observer { get; set; }

    public string? Recorder { get; set; }

    /// <summary>Pilots of the linked flights (anonymised without consent).</summary>
    public List<string> Pilots { get; set; } = [];

    public int? ChecklistPassed { get; set; }

    public int? ChecklistTotal { get; set; }

    public TestSessionStatus Status { get; set; }

    public string? CancelReason { get; set; }

    public string? Notes { get; set; }

    public List<TestObjectiveDto> Objectives { get; set; } = [];

    /// <summary>Linked flights, oldest first.</summary>
    public List<SessionFlightDto> Flights { get; set; } = [];
}

public class TestObjectiveDto
{
    public Guid Id { get; set; }

    public string? CriterionId { get; set; }

    public string? CriterionTitle { get; set; }

    public string Description { get; set; } = null!;

    public TestObjectiveResult Result { get; set; }

    public Guid? EvidenceFlightId { get; set; }

    public int? EvidenceFlightNumber { get; set; }
}

public class SessionFlightDto
{
    public Guid Id { get; set; }

    public int Number { get; set; }

    /// <summary>UTC.</summary>
    public DateTime StartTime { get; set; }

    public TimeSpan Duration { get; set; }

    public string? PilotName { get; set; }

    public PilotType? PilotType { get; set; }

    public string? Notes { get; set; }

    public FlightResult OverallResult { get; set; }
}

public class CreateUpdateTestSessionDto
{
    [Required]
    [StringLength(TestSessionConsts.MaxNameLength)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Start, UTC.</summary>
    public DateTime Date { get; set; }

    /// <summary>End, UTC.</summary>
    public DateTime? EndTime { get; set; }

    [Required]
    [StringLength(TestSessionConsts.MaxFieldLength)]
    public string Field { get; set; } = string.Empty;

    [StringLength(TestSessionConsts.MaxObserverLength)]
    public string? Observer { get; set; }

    [StringLength(TestSessionConsts.MaxRecorderLength)]
    public string? Recorder { get; set; }

    [Range(0, 150)]
    public double? WindSpeed { get; set; }

    [Range(0, 200)]
    public double? WindGust { get; set; }

    [Range(-40, 60)]
    public double? Temperature { get; set; }

    [Range(0, 1000)]
    public int? ChecklistPassed { get; set; }

    [Range(0, 1000)]
    public int? ChecklistTotal { get; set; }

    [StringLength(TestSessionConsts.MaxNotesLength)]
    public string? Notes { get; set; }

    [MaxLength(TestSessionConsts.MaxObjectives)]
    public List<TestObjectiveInputDto> Objectives { get; set; } = [];
}

public class TestObjectiveInputDto
{
    /// <summary>Id of an existing objective (keeps its result); null for a new one.</summary>
    public Guid? Id { get; set; }

    /// <summary>"SC-2", or null for a free task.</summary>
    [StringLength(TestSessionConsts.MaxCriterionIdLength)]
    public string? CriterionId { get; set; }

    [Required]
    [StringLength(TestSessionConsts.MaxObjectiveLength)]
    public string Description { get; set; } = string.Empty;
}

public class MarkTestObjectiveDto
{
    public TestObjectiveResult Result { get; set; }

    /// <summary>A flight of the session that shows the result.</summary>
    public Guid? EvidenceFlightId { get; set; }
}

public class CancelTestSessionDto
{
    [Required]
    [StringLength(TestSessionConsts.MaxCancelReasonLength)]
    public string Reason { get; set; } = string.Empty;
}

/// <summary>A flight that can be linked to a session.</summary>
public class LinkableFlightDto
{
    public Guid Id { get; set; }

    public int Number { get; set; }

    /// <summary>UTC.</summary>
    public DateTime StartTime { get; set; }

    public TimeSpan Duration { get; set; }

    public string? PilotName { get; set; }

    /// <summary>The session the flight belongs to now, if any.</summary>
    public string? CurrentSessionName { get; set; }
}

public class TestSessionFormOptionsDto
{
    public List<CriterionOptionDto> Criteria { get; set; } = [];

    public double WindLimit { get; set; }
}

public class CriterionOptionDto
{
    public string Id { get; set; } = null!;

    public string Title { get; set; } = null!;

    public string Target { get; set; } = null!;
}
