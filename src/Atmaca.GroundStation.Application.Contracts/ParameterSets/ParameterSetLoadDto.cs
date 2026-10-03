using System;

namespace Atmaca.GroundStation.ParameterSets;

/// <summary>Which version of a set a drone carries: that of the set's last configuration script for the drone.</summary>
public class ParameterSetLoadDto
{
    public Guid DroneId { get; set; }

    public string DroneName { get; set; } = string.Empty;

    /// <summary>Null when no script of the set has been generated for the drone.</summary>
    public int? LoadedVersion { get; set; }

    /// <summary>Generation time of that script (UTC).</summary>
    public DateTime? LoadedAt { get; set; }
}
