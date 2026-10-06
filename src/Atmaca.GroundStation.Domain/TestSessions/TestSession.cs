using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace Atmaca.GroundStation.TestSessions;

/// <summary>
/// A planned or completed field test with objectives, weather, people, checklist and linked flights (UC-22).
/// Flights refer to the session through <c>Flight.TestSessionId</c>. Planned → Completed when every objective is
/// marked, or Planned → Cancelled with a reason.
/// </summary>
public class TestSession : FullAuditedAggregateRoot<Guid>
{
    public string Name { get; private set; }

    /// <summary>Planned or actual start of the session (UTC).</summary>
    public DateTime Date { get; private set; }

    /// <summary>End of the session (UTC), when known.</summary>
    public DateTime? EndTime { get; private set; }

    public string Field { get; private set; }

    /// <summary>Mean wind speed in km/h.</summary>
    public double? WindSpeed { get; private set; }

    /// <summary>Gusts in km/h.</summary>
    public double? WindGust { get; private set; }

    /// <summary>Temperature in °C.</summary>
    public double? Temperature { get; private set; }

    /// <summary>Safety observer (NFR-L3).</summary>
    public string? Observer { get; private set; }

    /// <summary>Team member who records the results.</summary>
    public string? Recorder { get; private set; }

    /// <summary>Checklist items passed / checked (UC-22 step 7).</summary>
    public int? ChecklistPassed { get; private set; }

    public int? ChecklistTotal { get; private set; }

    public TestSessionStatus Status { get; private set; }

    public string? CancelReason { get; private set; }

    public string? Notes { get; private set; }

    /// <summary>In order of <see cref="TestObjective.Position"/>.</summary>
    public ICollection<TestObjective> Objectives { get; private set; }

    /// <summary>
    /// 22.0.E1: wind above the test limit, so the metrics of this session are not comparable with the success
    /// criteria.
    /// </summary>
    public bool IsWindAboveLimit => WindSpeed > TestSessionConsts.WindLimit;

    protected TestSession()
    {
        Name = null!;
        Field = null!;
        Objectives = new List<TestObjective>();
    }

    /// <summary>Demo data: its assessments do not count for the success criteria unless synthetic data is included.</summary>
    public bool IsSynthetic { get; private set; }

    public TestSession(Guid id, string name, DateTime date, string field)
        : base(id)
    {
        SetName(name);
        SetTimes(date, null);
        SetField(field);
        Status = TestSessionStatus.Planned;
        Objectives = new List<TestObjective>();
    }

    public TestSession MarkSynthetic()
    {
        IsSynthetic = true;
        return this;
    }

    [MemberNotNull(nameof(Name))]
    public TestSession SetName(string name)
    {
        Name = Check.NotNullOrWhiteSpace(name, nameof(name), TestSessionConsts.MaxNameLength).Trim();
        return this;
    }

    public TestSession SetTimes(DateTime start, DateTime? end)
    {
        if (end != null && end <= start)
        {
            throw new BusinessException(GroundStationDomainErrorCodes.TestSessionTimes);
        }

        Date = start;
        EndTime = end;
        return this;
    }

    [MemberNotNull(nameof(Field))]
    public TestSession SetField(string field)
    {
        Field = Check.NotNullOrWhiteSpace(field, nameof(field), TestSessionConsts.MaxFieldLength).Trim();
        return this;
    }

    public TestSession SetPeople(string? observer, string? recorder)
    {
        Observer = Normalize(Check.Length(observer, nameof(observer), TestSessionConsts.MaxObserverLength));
        Recorder = Normalize(Check.Length(recorder, nameof(recorder), TestSessionConsts.MaxRecorderLength));
        return this;
    }

    public TestSession SetConditions(double? windSpeed, double? windGust, double? temperature)
    {
        WindSpeed = windSpeed;
        WindGust = windGust;
        Temperature = temperature;
        return this;
    }

    public TestSession SetChecklist(int? passed, int? total)
    {
        if ((passed == null) != (total == null) || passed < 0 || total < 0 || passed > total)
        {
            throw new BusinessException(GroundStationDomainErrorCodes.TestSessionChecklist)
                .WithData("Passed", passed?.ToString() ?? "–")
                .WithData("Total", total?.ToString() ?? "–");
        }

        ChecklistPassed = passed;
        ChecklistTotal = total;
        return this;
    }

    public TestSession SetNotes(string? notes)
    {
        Notes = Normalize(Check.Length(notes, nameof(notes), TestSessionConsts.MaxNotesLength));
        return this;
    }

    /// <summary>
    /// Replaces the objectives (UC-22 step 5). An objective that keeps its id keeps its result; a changed text or
    /// criterion makes it open again.
    /// </summary>
    public TestSession SetObjectives(IEnumerable<(Guid Id, string? CriterionId, string Description)> objectives)
    {
        var list = objectives.ToList();
        Check.Range(list.Count, nameof(objectives), 0, TestSessionConsts.MaxObjectives);
        if (Status != TestSessionStatus.Planned && !IsSameObjectiveList(list))
        {
            // Completing a session judged exactly these objectives (UC-22 step 8).
            throw new BusinessException(GroundStationDomainErrorCodes.TestSessionObjectivesLocked)
                .WithData("Name", Name)
                .WithData("Status", Status.ToString().ToLowerInvariant());
        }

        var kept = new List<TestObjective>();
        for (var i = 0; i < list.Count; i++)
        {
            var (id, criterionId, description) = list[i];
            var existing = Objectives.FirstOrDefault(o => o.Id == id);
            if (existing == null)
            {
                kept.Add(new TestObjective(id, Id, i, criterionId, description));
            }
            else
            {
                existing.Change(i, criterionId, description);
                kept.Add(existing);
            }
        }

        foreach (var removed in Objectives.Except(kept).ToList())
        {
            Objectives.Remove(removed);
        }

        foreach (var added in kept.Except(Objectives).ToList())
        {
            Objectives.Add(added);
        }

        return this;
    }

    /// <param name="evidenceFlightId">A flight of this session that shows the result, if any.</param>
    /// <param name="sessionFlightIds">Ids of the flights linked to the session.</param>
    public TestSession MarkObjective(Guid objectiveId, TestObjectiveResult result, Guid? evidenceFlightId,
        IReadOnlyCollection<Guid> sessionFlightIds)
    {
        if (Status == TestSessionStatus.Cancelled)
        {
            throw new BusinessException(GroundStationDomainErrorCodes.TestSessionCancelled).WithData("Name", Name);
        }

        if (Status == TestSessionStatus.Completed && result == TestObjectiveResult.Open)
        {
            throw new BusinessException(GroundStationDomainErrorCodes.TestSessionResultRequired).WithData("Name", Name);
        }

        if (evidenceFlightId != null && !sessionFlightIds.Contains(evidenceFlightId.Value))
        {
            throw new BusinessException(GroundStationDomainErrorCodes.TestSessionFlightNotLinked);
        }

        var objective = Objectives.FirstOrDefault(o => o.Id == objectiveId)
                        ?? throw new Volo.Abp.Domain.Entities.EntityNotFoundException(typeof(TestObjective), objectiveId);
        objective.Mark(result, evidenceFlightId);
        return this;
    }

    /// <summary>A flight left the session: it can no longer be the evidence of an objective.</summary>
    public void ForgetFlight(Guid flightId)
    {
        foreach (var objective in Objectives.Where(o => o.EvidenceFlightId == flightId))
        {
            objective.Mark(objective.Result, null);
        }
    }

    /// <summary>UC-22 step 8: completed when every objective is marked passed or failed.</summary>
    public void Complete()
    {
        EnsurePlanned();
        var open = Objectives.Where(o => o.Result == TestObjectiveResult.Open).OrderBy(o => o.Position).ToList();
        if (open.Count > 0)
        {
            throw new BusinessException(GroundStationDomainErrorCodes.TestSessionObjectivesOpen)
                .WithData("Objectives", string.Join("; ", open.Select(o => o.Label)));
        }

        Status = TestSessionStatus.Completed;
    }

    /// <summary>UC-22 22.1: cancelled with a reason, for example the weather.</summary>
    public void Cancel(string reason)
    {
        EnsurePlanned();
        CancelReason = Check.NotNullOrWhiteSpace(reason, nameof(reason), TestSessionConsts.MaxCancelReasonLength).Trim();
        Status = TestSessionStatus.Cancelled;
    }

    private void EnsurePlanned()
    {
        if (Status != TestSessionStatus.Planned)
        {
            throw new BusinessException(GroundStationDomainErrorCodes.TestSessionNotPlanned)
                .WithData("Name", Name)
                .WithData("Status", Status.ToString().ToLowerInvariant());
        }
    }

    private bool IsSameObjectiveList(IReadOnlyList<(Guid Id, string? CriterionId, string Description)> list)
    {
        if (list.Count != Objectives.Count)
        {
            return false;
        }

        for (var i = 0; i < list.Count; i++)
        {
            var (id, criterionId, description) = list[i];
            var existing = Objectives.FirstOrDefault(o => o.Id == id);
            if (existing == null || existing.Position != i || existing.CriterionId != Normalize(criterionId) ||
                existing.Description != Normalize(description))
            {
                return false;
            }
        }

        return true;
    }

    private static string? Normalize(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
