using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Atmaca.GroundStation.Pilots;

namespace Atmaca.GroundStation.ParameterSets;

/// <summary>
/// The values of a set as edited in the form (UC-23): metres, seconds, m/s, mAh, mAh/m, V; the landing reserve in
/// percent. Property names are the field keys of <see cref="SafetyParameterFields"/>.
/// </summary>
public class SafetyParameterValuesDto
{
    public double RadiusR { get; set; }
    public double AltitudeH { get; set; }
    public double ReleaseMarginM { get; set; }
    public double FenceConfirmTime { get; set; }

    public double NominalCapacityC { get; set; }
    public double LandingReservePercent { get; set; }
    public double LandingAllowanceL { get; set; }
    public double ReturnCostK { get; set; }
    public double BatteryConfirmTime { get; set; }
    public double WarningTime { get; set; }
    public double CriticalCellVoltage { get; set; }

    public double RthAltitude { get; set; }
    public double FenceReturnAltitude { get; set; }
    public double TrackbackDistance { get; set; }
    public double SlowdownAltitude { get; set; }
    public double LandingSpeedHigh { get; set; }
    public double LandingSpeedLow { get; set; }
    public double FailsafeMinDistance { get; set; }
    public double GlobalMaxAltitude { get; set; }
    public double EasyMaxSpeed { get; set; }
    public double EasyMaxClimbRate { get; set; }
}

public class SafetyParameterSetDto
{
    /// <summary>Id of this version.</summary>
    public Guid Id { get; set; }

    public string Name { get; set; } = null!;

    public PilotType Type { get; set; }

    public int Version { get; set; }

    public int LatestVersion { get; set; }

    /// <summary>Only the latest version can be edited; older versions are read-only (UC-23 POST-1).</summary>
    public bool IsLatest => Version == LatestVersion;

    /// <summary>UTC.</summary>
    public DateTime CreatedAt { get; set; }

    public string? CreatedBy { get; set; }

    public SafetyParameterValuesDto Values { get; set; } = new();

    /// <summary>All versions of the set, newest first.</summary>
    public List<SafetyParameterSetVersionDto> Versions { get; set; } = [];

    /// <summary>Pilots assigned to the set (UC-23 step 2).</summary>
    public List<string> AssignedPilots { get; set; } = [];

    /// <summary>Version of the set loaded on each drone.</summary>
    public List<ParameterSetLoadDto> Drones { get; set; } = [];
}

public class SafetyParameterSetVersionDto
{
    public Guid Id { get; set; }

    public int Version { get; set; }

    /// <summary>UTC.</summary>
    public DateTime CreatedAt { get; set; }

    public string? CreatedBy { get; set; }

    public int ScriptCount { get; set; }
}

public class CreateSafetyParameterSetDto
{
    [Required]
    [StringLength(SafetyParameterSetConsts.MaxNameLength)]
    public string Name { get; set; } = string.Empty;

    public PilotType Type { get; set; }

    [Required]
    public SafetyParameterValuesDto Values { get; set; } = new();
}

public class ValidateSafetyParameterSetDto
{
    public PilotType Type { get; set; }

    [Required]
    public SafetyParameterValuesDto Values { get; set; } = new();
}

public class ParameterViolationDto
{
    /// <summary>Key from <see cref="SafetyParameterFields"/>.</summary>
    public string Field { get; set; } = null!;

    public string Message { get; set; } = null!;
}

/// <summary>UC-23 alternative 23.1.</summary>
public class GetReturnCostSuggestionInput
{
    /// <summary>Null: the only drone.</summary>
    public Guid? DroneId { get; set; }

    /// <summary>Battery type: nominal capacity C of the set in mAh.</summary>
    public double NominalCapacity { get; set; }
}

public class ReturnCostSuggestionDto
{
    /// <summary>Median of the return costs; null with fewer than <see cref="MinimumFlights"/> flights (23.0.E2).</summary>
    public double? Median { get; set; }

    public int MinimumFlights { get; set; }

    public string DroneName { get; set; } = null!;

    public double NominalCapacity { get; set; }

    public double? Min { get; set; }

    public double? Max { get; set; }

    /// <summary>Flights whose RTH segment gave a return cost, newest first.</summary>
    public List<ReturnCostFlightDto> Flights { get; set; } = [];
}

public class ReturnCostFlightDto
{
    public int Number { get; set; }

    /// <summary>UTC.</summary>
    public DateTime StartTime { get; set; }

    public string? BatteryLabel { get; set; }

    /// <summary>k in mAh/m.</summary>
    public double ReturnCost { get; set; }

    /// <summary>Horizontal distance of the RTH return leg [m]; null for flights analysed before it was stored.</summary>
    public double? ReturnDistance { get; set; }

    /// <summary>Charge used on the RTH return leg [mAh]; null for flights analysed before it was stored.</summary>
    public double? ReturnCharge { get; set; }
}
