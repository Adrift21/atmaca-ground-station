using System;
using System.Diagnostics.CodeAnalysis;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace Atmaca.GroundStation.Fleet;

/// <summary>
/// The physical air vehicle; target of configuration scripts (RAD Table 40).
/// </summary>
public class Drone : FullAuditedAggregateRoot<Guid>
{
    public string Name { get; private set; }

    public string? Frame { get; private set; }

    /// <summary>Take-off weight in grams.</summary>
    public int TakeoffWeight { get; private set; }

    /// <summary>INAV version flashed on the flight controller, e.g. "9.1.0".</summary>
    public string? FirmwareVersion { get; private set; }

    protected Drone()
    {
        Name = null!;
    }

    public Drone(Guid id, string name, string? frame, int takeoffWeight, string? firmwareVersion)
        : base(id)
    {
        SetName(name);
        Frame = Check.Length(frame, nameof(frame), DroneConsts.MaxFrameLength);
        TakeoffWeight = Check.Range(takeoffWeight, nameof(takeoffWeight), 0, 25_000);
        SetFirmwareVersion(firmwareVersion);
    }

    [MemberNotNull(nameof(Name))]
    public Drone SetName(string name)
    {
        Name = Check.NotNullOrWhiteSpace(name, nameof(name), DroneConsts.MaxNameLength);
        return this;
    }

    public Drone SetFirmwareVersion(string? firmwareVersion)
    {
        FirmwareVersion = Check.Length(firmwareVersion, nameof(firmwareVersion), DroneConsts.MaxFirmwareVersionLength);
        return this;
    }
}
