using System;
using Atmaca.GroundStation.Pilots;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace Atmaca.GroundStation.ParameterSets;

/// <summary>
/// One version of a named safety parameter set (UC-23). Each row is immutable: an edit creates the next
/// version with <see cref="CreateNextVersion"/>, so earlier versions stay read-only. All versions of a set
/// share the same <see cref="Name"/>; (Name, Version) is unique. The author is <c>CreatorId</c>.
/// </summary>
public class SafetyParameterSet : AuditedAggregateRoot<Guid>
{
    public string Name { get; private set; }

    public PilotType Type { get; private set; }

    /// <summary>1, 2, 3 … within the set.</summary>
    public int Version { get; private set; }

    public Guid? PreviousVersionId { get; private set; }

    public FenceRule FenceRule { get; private set; }

    public BatteryRthRule BatteryRthRule { get; private set; }

    public ReturnSettings ReturnSettings { get; private set; }

    protected SafetyParameterSet()
    {
        Name = null!;
        FenceRule = null!;
        BatteryRthRule = null!;
        ReturnSettings = null!;
    }

    public SafetyParameterSet(
        Guid id,
        string name,
        PilotType type,
        FenceRule fenceRule,
        BatteryRthRule batteryRthRule,
        ReturnSettings returnSettings)
        : this(id, name, type, version: 1, previousVersionId: null, fenceRule, batteryRthRule, returnSettings)
    {
    }

    private SafetyParameterSet(
        Guid id,
        string name,
        PilotType type,
        int version,
        Guid? previousVersionId,
        FenceRule fenceRule,
        BatteryRthRule batteryRthRule,
        ReturnSettings returnSettings)
        : base(id)
    {
        Name = Check.NotNullOrWhiteSpace(name, nameof(name), SafetyParameterSetConsts.MaxNameLength);
        Type = type;
        Version = version;
        PreviousVersionId = previousVersionId;
        FenceRule = Check.NotNull(fenceRule, nameof(fenceRule)).Copy();
        BatteryRthRule = Check.NotNull(batteryRthRule, nameof(batteryRthRule)).Copy();
        ReturnSettings = Check.NotNull(returnSettings, nameof(returnSettings)).Copy();
    }

    /// <summary>
    /// Creates the next version of this set with new values (UC-23 alternative 23.2). This version is not
    /// changed. The caller must make sure that this is the latest version.
    /// </summary>
    public SafetyParameterSet CreateNextVersion(
        Guid id,
        FenceRule fenceRule,
        BatteryRthRule batteryRthRule,
        ReturnSettings returnSettings)
    {
        return new SafetyParameterSet(id, Name, Type, Version + 1, Id, fenceRule, batteryRthRule, returnSettings);
    }

    /// <summary>Copies the values into a new set (version 1) with another name (UC-23 step 3).</summary>
    public SafetyParameterSet CopyAs(Guid id, string name)
    {
        return new SafetyParameterSet(id, name, Type, FenceRule, BatteryRthRule, ReturnSettings);
    }
}
