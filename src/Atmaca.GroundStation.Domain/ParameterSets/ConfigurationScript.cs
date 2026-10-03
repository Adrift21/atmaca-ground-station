using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace Atmaca.GroundStation.ParameterSets;

/// <summary>
/// A generated INAV CLI script for one parameter-set version, drone and firmware version (UC-24).
/// Recorded so that it is always known which configuration was loaded on the drone. Immutable.
/// </summary>
public class ConfigurationScript : CreationAuditedAggregateRoot<Guid>
{
    public Guid SafetyParameterSetId { get; private set; }

    public Guid DroneId { get; private set; }

    /// <summary>Target INAV version; selects the mapping template (NFR-S2).</summary>
    public string FirmwareVersion { get; private set; }

    public int FirstLogicSlot { get; private set; }

    public string Text { get; private set; }

    /// <summary>SHA-256 of the script body (the lines below the header), lower-case hex, as printed in the header.</summary>
    public string Hash { get; private set; }

    public DateTime GeneratedAt { get; private set; }

    /// <summary>User name of the administrator who generated the script.</summary>
    public string? GeneratedBy { get; private set; }

    protected ConfigurationScript()
    {
        FirmwareVersion = null!;
        Text = null!;
        Hash = null!;
    }

    public ConfigurationScript(
        Guid id,
        Guid safetyParameterSetId,
        Guid droneId,
        string firmwareVersion,
        int firstLogicSlot,
        string text,
        string hash,
        DateTime generatedAt,
        string? generatedBy)
        : base(id)
    {
        SafetyParameterSetId = safetyParameterSetId;
        DroneId = droneId;
        FirmwareVersion = Check.NotNullOrWhiteSpace(firmwareVersion, nameof(firmwareVersion),
            ConfigurationScriptConsts.MaxFirmwareVersionLength);
        FirstLogicSlot = Check.Range(firstLogicSlot, nameof(firstLogicSlot), 0, int.MaxValue);
        Text = Check.NotNullOrWhiteSpace(text, nameof(text));
        Hash = Check.NotNullOrWhiteSpace(hash, nameof(hash),
            ConfigurationScriptConsts.HashLength, ConfigurationScriptConsts.HashLength);
        GeneratedAt = generatedAt;
        GeneratedBy = Check.Length(generatedBy, nameof(generatedBy), ConfigurationScriptConsts.MaxGeneratedByLength);
    }
}
