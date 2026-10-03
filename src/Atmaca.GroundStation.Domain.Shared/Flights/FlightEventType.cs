namespace Atmaca.GroundStation.Flights;

public enum FlightEventType
{
    Arm = 1,
    ModeChange = 2,
    RthStart = 3,
    FenceBreach = 4,
    FenceRelease = 5,
    Failsafe = 6,
    LinkLost = 7,
    Override = 8,
    Landing = 9,
    Disarm = 10
}
