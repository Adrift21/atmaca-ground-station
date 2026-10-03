using System;

namespace Atmaca.GroundStation.Pilots;

/// <summary>
/// Flight modes a transmitter profile lets the pilot select (RAD Figure 5, FlightMode [1..3]).
/// </summary>
[Flags]
public enum AllowedFlightModes
{
    None = 0,
    Easy = 1,
    Normal = 2,
    Sport = 4
}
