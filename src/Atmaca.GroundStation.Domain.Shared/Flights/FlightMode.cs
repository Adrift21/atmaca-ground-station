namespace Atmaca.GroundStation.Flights;

/// <summary>
/// Flight mode of a normalized telemetry sample (column <c>flight_mode</c> in samples/*.csv).
/// The parser maps INAV's mode flags to these values.
/// </summary>
public enum FlightMode
{
    Unknown = 0,
    Easy = 1,
    Normal = 2,
    Sport = 3,
    Rth = 4,
    Land = 5
}
