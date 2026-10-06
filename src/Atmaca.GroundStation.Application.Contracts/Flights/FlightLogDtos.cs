using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Atmaca.GroundStation.Pilots;
using Volo.Abp.Content;

namespace Atmaca.GroundStation.Flights;

/// <summary>Upload form of UC-18; the metadata is copied to every flight found in the log.</summary>
public class UploadFlightLogDto
{
    [Required]
    public IRemoteStreamContent File { get; set; } = null!;

    /// <summary>Null: the only drone in the fleet.</summary>
    public Guid? DroneId { get; set; }

    public Guid? PilotId { get; set; }

    public Guid? BatteryId { get; set; }

    public Guid? TestSessionId { get; set; }

    /// <summary>Set version loaded on the drone during the flights; the fence and battery metrics use it.</summary>
    public Guid? SafetyParameterSetId { get; set; }

    [StringLength(FlightLogConsts.MaxNotesLength)]
    public string? Notes { get; set; }
}

public class FlightLogDto
{
    public Guid Id { get; set; }

    public string FileName { get; set; } = string.Empty;

    /// <summary>UTC.</summary>
    public DateTime UploadedAt { get; set; }

    /// <summary>User name of the uploader, also when the account was deleted later.</summary>
    public string? UploadedBy { get; set; }

    public long FileSize { get; set; }

    public string Checksum { get; set; } = string.Empty;

    public FlightLogStatus Status { get; set; }

    public string? StatusMessage { get; set; }

    public string? FirmwareVersion { get; set; }

    public double? FramesLostPercent { get; set; }

    /// <summary>Not a flight controller log (demo data, normalized CSV import); never counts for SC-9.</summary>
    public bool IsSynthetic { get; set; }

    /// <summary>False for the demo logs, which have no stored file.</summary>
    public bool HasOriginal { get; set; }

    public List<FlightLogFlightDto> Flights { get; set; } = [];
}

public class FlightLogFlightDto
{
    public Guid Id { get; set; }

    public int Number { get; set; }

    public int IndexInLog { get; set; }

    public TimeSpan Duration { get; set; }

    public double MaxDistance { get; set; }

    public FlightResult OverallResult { get; set; }
}

public class FlightLogUploadOptionsDto
{
    public List<LookupDto> Drones { get; set; } = [];

    public List<UploadPilotDto> Pilots { get; set; } = [];

    public List<LookupDto> Batteries { get; set; } = [];

    public List<UploadTestSessionDto> TestSessions { get; set; } = [];

    /// <summary>All versions, latest first within a set.</summary>
    public List<ParameterSetLookupDto> ParameterSets { get; set; } = [];

    /// <summary>The set version each drone carries now (its last configuration script).</summary>
    public List<DroneLoadedSetDto> LoadedSets { get; set; } = [];

    /// <summary>Accepted extensions, e.g. ".csv, .txt, .bbl, .bfl".</summary>
    public List<string> Extensions { get; set; } = [];
}

public class UploadPilotDto
{
    public Guid Id { get; set; }

    /// <summary>Anonymous ("Pilot #n") without data consent.</summary>
    public string Name { get; set; } = string.Empty;

    public PilotType Type { get; set; }

    /// <summary>The pilot's assigned set; shown next to the set on the drone (the default is automatic).</summary>
    public Guid? SafetyParameterSetId { get; set; }
}

public class UploadTestSessionDto
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    /// <summary>UTC.</summary>
    public DateTime Date { get; set; }
}

public class DroneLoadedSetDto
{
    public Guid DroneId { get; set; }

    public Guid SetId { get; set; }

    public string SetName { get; set; } = string.Empty;

    public int Version { get; set; }

    /// <summary>UTC.</summary>
    public DateTime GeneratedAt { get; set; }
}
