using System;
using System.Diagnostics.CodeAnalysis;
using Atmaca.GroundStation.SuccessCriteria;
using Volo.Abp;
using Volo.Abp.Domain.Entities;

namespace Atmaca.GroundStation.TestSessions;

/// <summary>
/// One objective of a test session, usually a success criterion ("SC-2") or a free task, with its result and the
/// flight that shows it (UC-22, mock-up "Test session").
/// </summary>
public class TestObjective : Entity<Guid>
{
    public Guid TestSessionId { get; private set; }

    public int Position { get; private set; }

    /// <summary>Success criterion the objective tests, e.g. "SC-6"; null for a free task.</summary>
    public string? CriterionId { get; private set; }

    public string Description { get; private set; }

    public TestObjectiveResult Result { get; private set; }

    /// <summary>Flight of the session that shows the result.</summary>
    public Guid? EvidenceFlightId { get; private set; }

    /// <summary>"SC-6 Guest geofence" or the free text.</summary>
    public string Label => CriterionId == null ? Description : $"{CriterionId} {Description}";

    protected TestObjective()
    {
        Description = null!;
    }

    internal TestObjective(Guid id, Guid testSessionId, int position, string? criterionId, string description)
        : base(id)
    {
        TestSessionId = testSessionId;
        Change(position, criterionId, description);
    }

    [MemberNotNull(nameof(Description))]
    internal void Change(int position, string? criterionId, string description)
    {
        criterionId = string.IsNullOrWhiteSpace(criterionId) ? null : criterionId.Trim();
        if (criterionId != null && SuccessCriteriaCatalog.Find(criterionId) == null)
        {
            throw new ArgumentException($"Unknown success criterion: {criterionId}", nameof(criterionId));
        }

        description = Check.NotNullOrWhiteSpace(description, nameof(description), TestSessionConsts.MaxObjectiveLength).Trim();
        if (criterionId != CriterionId || description != Description)
        {
            Result = TestObjectiveResult.Open;
            EvidenceFlightId = null;
        }

        Position = position;
        CriterionId = criterionId;
        Description = description;
    }

    internal void Mark(TestObjectiveResult result, Guid? evidenceFlightId)
    {
        Result = result;
        EvidenceFlightId = evidenceFlightId;
    }
}
