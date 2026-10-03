namespace Atmaca.GroundStation.Flights;

/// <summary>
/// Why an automatic return was started (column <c>rth_reason</c> in samples/*.csv).
/// </summary>
public enum RthReason
{
    None = 0,
    Pilot = 1,
    Fence = 2,
    Battery = 3,
    Failsafe = 4
}
