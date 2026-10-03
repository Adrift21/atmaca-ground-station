using System;
using System.Collections.Generic;
using Atmaca.GroundStation.Pilots;

namespace Atmaca.GroundStation.ParameterSets;

/// <summary>Latest version of a named set, as listed on the Safety Parameters page.</summary>
public class SafetyParameterSetListItemDto
{
    /// <summary>Id of the latest version.</summary>
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public PilotType Type { get; set; }

    public int Version { get; set; }

    /// <summary>Pilots assigned to any version of the set.</summary>
    public List<string> AssignedPilots { get; set; } = [];

    public double RadiusR { get; set; }

    public double AltitudeH { get; set; }

    public double RthAltitude { get; set; }

    /// <summary>Creation time of the latest version (UTC).</summary>
    public DateTime UpdatedAt { get; set; }

    /// <summary>Version of the set loaded on each drone; a warning while the latest one is not.</summary>
    public List<ParameterSetLoadDto> Drones { get; set; } = [];
}
