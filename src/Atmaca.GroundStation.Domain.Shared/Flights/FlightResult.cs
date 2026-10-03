namespace Atmaca.GroundStation.Flights;

/// <summary>
/// Overall result of a flight against the success criteria that apply to it.
/// </summary>
public enum FlightResult
{
    NotEvaluated = 0,
    Pass = 1,
    Fail = 2,
    Warnings = 3,
    Crash = 4
}
