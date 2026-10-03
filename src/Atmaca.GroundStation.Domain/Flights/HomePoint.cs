using System.Collections.Generic;
using Volo.Abp.Domain.Values;

namespace Atmaca.GroundStation.Flights;

/// <summary>
/// Position recorded at arming; reference for distance, fence and landing error (RAD Table 40).
/// </summary>
public class HomePoint : ValueObject
{
    public double Latitude { get; private set; }

    public double Longitude { get; private set; }

    /// <summary>Altitude above mean sea level in metres, if known (0 otherwise).</summary>
    public double Altitude { get; private set; }

    private HomePoint()
    {
    }

    public HomePoint(double latitude, double longitude, double altitude)
    {
        Latitude = latitude;
        Longitude = longitude;
        Altitude = altitude;
    }

    /// <summary>
    /// EF Core tracks an owned value object as part of exactly one owner, so an instance must never be
    /// shared between two entities (e.g. two flights from the same field). Owners store a copy.
    /// </summary>
    internal HomePoint Copy() => (HomePoint)MemberwiseClone();

    protected override IEnumerable<object> GetAtomicValues()
    {
        yield return Latitude;
        yield return Longitude;
        yield return Altitude;
    }
}
