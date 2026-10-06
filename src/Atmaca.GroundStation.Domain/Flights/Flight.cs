using System;
using System.Collections.Generic;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace Atmaca.GroundStation.Flights;

/// <summary>
/// One arming-to-disarming period of a <see cref="FlightLog"/>. Owns its events and metrics.
/// Telemetry samples belong to the flight as well, but are stored and loaded separately
/// (<see cref="TelemetrySample"/>) because a flight has thousands of them.
/// </summary>
public class Flight : AuditedEntity<Guid>
{
    public Guid FlightLogId { get; private set; }

    /// <summary>Project-wide flight number shown in the UI ("Flight #23").</summary>
    public int Number { get; private set; }

    /// <summary>1-based position of the flight within its log.</summary>
    public int IndexInLog { get; private set; }

    public DateTime StartTime { get; private set; }

    public TimeSpan Duration { get; private set; }

    /// <summary>Maximum horizontal distance from home in metres.</summary>
    public double MaxDistance { get; private set; }

    /// <summary>Maximum altitude above home in metres.</summary>
    public double MaxAltitude { get; private set; }

    public double ConsumedMah { get; private set; }

    public FlightResult OverallResult { get; private set; }

    public string? Notes { get; private set; }

    /// <summary>Comma-separated free tags.</summary>
    public string? Tags { get; private set; }

    public Guid DroneId { get; private set; }

    public Guid? PilotId { get; private set; }

    public Guid? BatteryId { get; private set; }

    public Guid? TestSessionId { get; private set; }

    /// <summary>
    /// Safety parameter set version loaded on the drone during the flight. The fence and battery
    /// metrics (SC-5, SC-6) are evaluated against its values.
    /// </summary>
    public Guid? SafetyParameterSetId { get; private set; }

    /// <summary>From a synthetic log (demo data, normalized CSV import); see <see cref="FlightLog.IsSynthetic"/>.</summary>
    public bool IsSynthetic { get; private set; }

    public HomePoint HomePoint { get; private set; }

    public ICollection<FlightEvent> Events { get; private set; }

    public ICollection<PerformanceMetric> Metrics { get; private set; }

    protected Flight()
    {
        HomePoint = null!;
        Events = new List<FlightEvent>();
        Metrics = new List<PerformanceMetric>();
    }

    internal Flight(Guid id, Guid flightLogId, int number, int indexInLog, Guid droneId, DateTime startTime,
        HomePoint homePoint)
        : base(id)
    {
        FlightLogId = flightLogId;
        Number = Check.Range(number, nameof(number), 1, int.MaxValue);
        IndexInLog = Check.Range(indexInLog, nameof(indexInLog), 1, int.MaxValue);
        DroneId = droneId;
        StartTime = startTime;
        HomePoint = Check.NotNull(homePoint, nameof(homePoint)).Copy();
        Events = new List<FlightEvent>();
        Metrics = new List<PerformanceMetric>();
    }

    /// <summary>Start time and home point found by a (re-)analysis of the log.</summary>
    internal Flight SetRecording(DateTime startTime, HomePoint homePoint)
    {
        StartTime = startTime;
        HomePoint = Check.NotNull(homePoint, nameof(homePoint)).Copy();
        return this;
    }

    public Flight SetSummary(TimeSpan duration, double maxDistance, double maxAltitude, double consumedMah)
    {
        Duration = duration;
        MaxDistance = maxDistance;
        MaxAltitude = maxAltitude;
        ConsumedMah = consumedMah;
        return this;
    }

    public Flight SetResult(FlightResult result)
    {
        OverallResult = result;
        return this;
    }

    public Flight LinkPilot(Guid? pilotId)
    {
        PilotId = pilotId;
        return this;
    }

    public Flight LinkBattery(Guid? batteryId)
    {
        BatteryId = batteryId;
        return this;
    }

    public Flight LinkTestSession(Guid? testSessionId)
    {
        TestSessionId = testSessionId;
        return this;
    }

    public Flight UseParameterSet(Guid? safetyParameterSetId)
    {
        SafetyParameterSetId = safetyParameterSetId;
        return this;
    }

    public Flight MarkSynthetic(bool isSynthetic)
    {
        IsSynthetic = isSynthetic;
        return this;
    }

    public Flight SetNotes(string? notes)
    {
        Notes = Check.Length(notes, nameof(notes), FlightConsts.MaxNotesLength);
        return this;
    }

    public Flight SetTags(string? tags)
    {
        Tags = Check.Length(tags, nameof(tags), FlightConsts.MaxTagsLength);
        return this;
    }

    public FlightEvent AddEvent(Guid id, double time, FlightEventType type, string? reason = null,
        double? latitude = null, double? longitude = null)
    {
        var flightEvent = new FlightEvent(id, Id, time, type, reason, latitude, longitude);
        Events.Add(flightEvent);
        return flightEvent;
    }

    public PerformanceMetric AddMetric(Guid id, string name, double value, string unit,
        double? threshold = null, bool? passed = null)
    {
        var metric = new PerformanceMetric(id, Id, name, value, unit, threshold, passed);
        Metrics.Add(metric);
        return metric;
    }

    /// <summary>Removes events and metrics before a re-analysis stores new ones.</summary>
    public void ClearAnalysis()
    {
        Events.Clear();
        Metrics.Clear();
        OverallResult = FlightResult.NotEvaluated;
    }
}
