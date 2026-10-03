using System.Collections.Generic;
using Volo.Abp.Domain.Values;

namespace Atmaca.GroundStation.ParameterSets;

/// <summary>
/// Return, landing and global limits of a parameter set (RAD Figure 5). Metres and m/s; the script
/// generator converts to INAV units.
/// </summary>
public class ReturnSettings : ValueObject
{
    public double RthAltitude { get; private set; }

    public double FenceReturnAltitude { get; private set; }

    public double TrackbackDistance { get; private set; }

    /// <summary>Altitude below which the landing switches to <see cref="LandingSpeedLow"/>.</summary>
    public double SlowdownAltitude { get; private set; }

    public double LandingSpeedHigh { get; private set; }

    public double LandingSpeedLow { get; private set; }

    /// <summary>Below this distance from home, a failsafe lands instead of returning.</summary>
    public double FailsafeMinDistance { get; private set; }

    /// <summary>At most 120 m (SHGM, NFR-L2).</summary>
    public double GlobalMaxAltitude { get; private set; }

    public double EasyMaxSpeed { get; private set; }

    public double EasyMaxClimbRate { get; private set; }

    private ReturnSettings()
    {
    }

    public ReturnSettings(
        double rthAltitude,
        double fenceReturnAltitude,
        double trackbackDistance,
        double slowdownAltitude,
        double landingSpeedHigh,
        double landingSpeedLow,
        double failsafeMinDistance,
        double globalMaxAltitude,
        double easyMaxSpeed,
        double easyMaxClimbRate)
    {
        RthAltitude = rthAltitude;
        FenceReturnAltitude = fenceReturnAltitude;
        TrackbackDistance = trackbackDistance;
        SlowdownAltitude = slowdownAltitude;
        LandingSpeedHigh = landingSpeedHigh;
        LandingSpeedLow = landingSpeedLow;
        FailsafeMinDistance = failsafeMinDistance;
        GlobalMaxAltitude = globalMaxAltitude;
        EasyMaxSpeed = easyMaxSpeed;
        EasyMaxClimbRate = easyMaxClimbRate;
    }

    /// <summary>
    /// EF Core tracks an owned value object as part of exactly one owner, so an instance must never be
    /// shared between two entities (e.g. two versions of a set). Owners store a copy.
    /// </summary>
    internal ReturnSettings Copy() => (ReturnSettings)MemberwiseClone();

    protected override IEnumerable<object> GetAtomicValues()
    {
        yield return RthAltitude;
        yield return FenceReturnAltitude;
        yield return TrackbackDistance;
        yield return SlowdownAltitude;
        yield return LandingSpeedHigh;
        yield return LandingSpeedLow;
        yield return FailsafeMinDistance;
        yield return GlobalMaxAltitude;
        yield return EasyMaxSpeed;
        yield return EasyMaxClimbRate;
    }
}
