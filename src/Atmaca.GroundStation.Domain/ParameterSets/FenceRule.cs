using System.Collections.Generic;
using Volo.Abp.Domain.Values;

namespace Atmaca.GroundStation.ParameterSets;

/// <summary>
/// Guest geofence: radius R, altitude H, release margin m and confirmation time (RAD Figure 5).
/// Range and cross-field rules are checked by the parameter-set validator (UC-23), not here.
/// </summary>
public class FenceRule : ValueObject
{
    /// <summary>Fence radius R in metres.</summary>
    public double RadiusR { get; private set; }

    /// <summary>Fence altitude H in metres.</summary>
    public double AltitudeH { get; private set; }

    /// <summary>Release margin m in metres: control returns inside R − m.</summary>
    public double ReleaseMarginM { get; private set; }

    /// <summary>Debounce time in seconds before a breach is confirmed (NFR-R6).</summary>
    public double ConfirmTime { get; private set; }

    private FenceRule()
    {
    }

    public FenceRule(double radiusR, double altitudeH, double releaseMarginM, double confirmTime)
    {
        RadiusR = radiusR;
        AltitudeH = altitudeH;
        ReleaseMarginM = releaseMarginM;
        ConfirmTime = confirmTime;
    }

    /// <summary>Radius of the release boundary, R − m.</summary>
    public double ReleaseRadius => RadiusR - ReleaseMarginM;

    /// <summary>Altitude of the release boundary, H − m.</summary>
    public double ReleaseAltitude => AltitudeH - ReleaseMarginM;

    /// <summary>
    /// EF Core tracks an owned value object as part of exactly one owner, so an instance must never be
    /// shared between two entities (e.g. two versions of a set). Owners store a copy.
    /// </summary>
    internal FenceRule Copy() => (FenceRule)MemberwiseClone();

    protected override IEnumerable<object> GetAtomicValues()
    {
        yield return RadiusR;
        yield return AltitudeH;
        yield return ReleaseMarginM;
        yield return ConfirmTime;
    }
}
