using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Atmaca.GroundStation.Pilots;

namespace Atmaca.GroundStation.Flights;

/// <summary>Everything the flight analysis page shows (UC-20).</summary>
public class FlightAnalysisDto
{
    public Guid Id { get; set; }

    public int Number { get; set; }

    public int IndexInLog { get; set; }

    /// <summary>UTC.</summary>
    public DateTime StartTime { get; set; }

    public TimeSpan Duration { get; set; }

    public double MaxDistance { get; set; }

    public double MaxAltitude { get; set; }

    public double ConsumedMah { get; set; }

    public FlightResult OverallResult { get; set; }

    public string? Notes { get; set; }

    public string? Tags { get; set; }

    /// <summary>Name only with the pilot's consent, otherwise "Pilot #n" (UC-17).</summary>
    public string? PilotName { get; set; }

    public PilotType? PilotType { get; set; }

    public string? BatteryLabel { get; set; }

    public string DroneName { get; set; } = null!;

    public Guid? TestSessionId { get; set; }

    public string? TestSessionName { get; set; }

    public FlightParameterSetDto? ParameterSet { get; set; }

    /// <summary>The set was chosen at upload; otherwise it is the one loaded on the drone at the time of the flight.</summary>
    public bool ParameterSetChosenAtUpload { get; set; }

    /// <summary>Demo data or a normalized CSV import; not counted for the success criteria by default.</summary>
    public bool IsSynthetic { get; set; }

    public double HomeLatitude { get; set; }

    public double HomeLongitude { get; set; }

    /// <summary>Last armed position; null without telemetry.</summary>
    public double? TouchdownLatitude { get; set; }

    public double? TouchdownLongitude { get; set; }

    public Guid FlightLogId { get; set; }

    public string LogFileName { get; set; } = null!;

    public FlightLogStatus LogStatus { get; set; }

    public string? LogStatusMessage { get; set; }

    public List<FlightMetricDto> Metrics { get; set; } = [];

    /// <summary>Ordered by time.</summary>
    public List<FlightEventDto> Events { get; set; } = [];

    /// <summary>Null when the flight has no stored samples (demo flights).</summary>
    public FlightTelemetryDto? Telemetry { get; set; }
}

public class FlightParameterSetDto
{
    public Guid Id { get; set; }

    public string Name { get; set; } = null!;

    public int Version { get; set; }

    public PilotType Type { get; set; }

    /// <summary>Fence radius R in metres.</summary>
    public double FenceRadius { get; set; }

    /// <summary>R − m: inside this radius the fence releases the drone.</summary>
    public double ReleaseRadius { get; set; }

    /// <summary>Fence altitude H in metres.</summary>
    public double FenceAltitude { get; set; }
}

public class FlightMetricDto
{
    /// <summary>Key from <c>MetricNames</c>.</summary>
    public string Name { get; set; } = null!;

    public double Value { get; set; }

    public string Unit { get; set; } = null!;

    public double? Threshold { get; set; }

    public bool? Passed { get; set; }
}

public class FlightEventDto
{
    /// <summary>Seconds since the arming.</summary>
    public double Time { get; set; }

    public FlightEventType Type { get; set; }

    public string? Reason { get; set; }

    public double? Latitude { get; set; }

    public double? Longitude { get; set; }
}

/// <summary>
/// The samples drawn on the map and the charts, column by column. Downsampled for display (NFR-P5); one index is one
/// moment in every column.
/// </summary>
public class FlightTelemetryDto
{
    /// <summary>Number of stored samples before downsampling.</summary>
    public int SampleCount { get; set; }

    /// <summary>Seconds since the arming.</summary>
    public double[] Time { get; set; } = [];

    public double[] Latitude { get; set; } = [];

    public double[] Longitude { get; set; } = [];

    /// <summary>Metres above home.</summary>
    public double[] Altitude { get; set; } = [];

    /// <summary>m/s.</summary>
    public double[] GroundSpeed { get; set; } = [];

    /// <summary>Horizontal distance to home in metres.</summary>
    public double[] Distance { get; set; } = [];

    /// <summary>V.</summary>
    public double[] Voltage { get; set; } = [];

    /// <summary>A.</summary>
    public double[] Current { get; set; } = [];

    /// <summary>mAh drawn since the arming.</summary>
    public double[] Charge { get; set; } = [];

    public FlightMode[] Mode { get; set; } = [];
}

/// <summary>UC-20 alternative 20.2: statistics of a selected time range, from all samples.</summary>
public class FlightSegmentStatisticsDto
{
    /// <summary>Seconds since the arming.</summary>
    public double From { get; set; }

    public double To { get; set; }

    public int SampleCount { get; set; }

    public double DistanceTravelled { get; set; }

    public double MaxDistance { get; set; }

    public double MinAltitude { get; set; }

    public double MaxAltitude { get; set; }

    public double MeanAltitude { get; set; }

    public double MaxGroundSpeed { get; set; }

    public double MeanGroundSpeed { get; set; }

    public double MinVoltage { get; set; }

    public double MaxCurrent { get; set; }

    public double MeanCurrent { get; set; }

    public double ChargeUsed { get; set; }
}

/// <summary>UC-20 step 7: the Analyst's note and tags.</summary>
public class UpdateFlightNotesDto
{
    [StringLength(FlightConsts.MaxNotesLength)]
    public string? Notes { get; set; }

    /// <summary>Comma-separated.</summary>
    [StringLength(FlightConsts.MaxTagsLength)]
    public string? Tags { get; set; }
}
