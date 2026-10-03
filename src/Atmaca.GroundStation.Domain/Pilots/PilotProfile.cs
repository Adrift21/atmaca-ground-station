using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace Atmaca.GroundStation.Pilots;

/// <summary>
/// A transmitter model (Owner or Guest) with its allowed modes and locked switches (RAD Table 40).
/// </summary>
public class PilotProfile : AuditedAggregateRoot<Guid>
{
    public string Name { get; private set; }

    public PilotType Type { get; private set; }

    public AllowedFlightModes AllowedModes { get; private set; }

    /// <summary>Switches without effect in this profile, e.g. "SB,SC" (NFR-U4).</summary>
    public string? LockedSwitches { get; private set; }

    public bool FenceAlwaysOn { get; private set; }

    protected PilotProfile()
    {
        Name = null!;
    }

    public PilotProfile(
        Guid id,
        string name,
        PilotType type,
        AllowedFlightModes allowedModes,
        string? lockedSwitches,
        bool fenceAlwaysOn)
        : base(id)
    {
        Name = Check.NotNullOrWhiteSpace(name, nameof(name), PilotProfileConsts.MaxNameLength);
        Type = type;
        AllowedModes = allowedModes;
        LockedSwitches = Check.Length(lockedSwitches, nameof(lockedSwitches), PilotProfileConsts.MaxLockedSwitchesLength);
        FenceAlwaysOn = fenceAlwaysOn;
    }
}
