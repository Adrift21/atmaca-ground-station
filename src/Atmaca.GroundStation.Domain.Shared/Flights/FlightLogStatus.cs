namespace Atmaca.GroundStation.Flights;

/// <summary>
/// Processing state of an uploaded log (RAD Figure 11).
/// </summary>
public enum FlightLogStatus
{
    Uploaded = 0,
    Decoding = 1,
    Analysing = 2,
    Analyzed = 3,
    AnalyzedWithWarnings = 4,
    Failed = 5
}
