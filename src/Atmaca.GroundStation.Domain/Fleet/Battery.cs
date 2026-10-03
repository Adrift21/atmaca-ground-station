using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace Atmaca.GroundStation.Fleet;

/// <summary>
/// A labelled LiPo pack; its nominal capacity feeds the battery-RTH estimate (RAD Table 40).
/// </summary>
public class Battery : FullAuditedAggregateRoot<Guid>
{
    public string Label { get; private set; }

    public int CellCount { get; private set; }

    /// <summary>Nominal capacity in mAh.</summary>
    public int NominalCapacity { get; private set; }

    public int CycleCount { get; private set; }

    protected Battery()
    {
        Label = null!;
    }

    public Battery(Guid id, string label, int cellCount, int nominalCapacity, int cycleCount = 0)
        : base(id)
    {
        Label = Check.NotNullOrWhiteSpace(label, nameof(label), BatteryConsts.MaxLabelLength);
        CellCount = Check.Range(cellCount, nameof(cellCount), 1, 14);
        NominalCapacity = Check.Range(nominalCapacity, nameof(nominalCapacity), 1, 100_000);
        CycleCount = Check.Range(cycleCount, nameof(cycleCount), 0, int.MaxValue);
    }

    public void AddCycle()
    {
        CycleCount++;
    }
}
