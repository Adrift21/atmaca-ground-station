namespace Atmaca.GroundStation.TestSessions;

public static class TestSessionConsts
{
    public const int MaxNameLength = 128;
    public const int MaxFieldLength = 128;
    public const int MaxObserverLength = 64;
    public const int MaxRecorderLength = 64;
    public const int MaxNotesLength = 4000;
    public const int MaxCancelReasonLength = 256;
    public const int MaxObjectiveLength = 256;
    public const int MaxCriterionIdLength = 8;
    public const int MaxObjectives = 20;

    /// <summary>
    /// Mean wind speed in km/h up to which flight results are comparable with the success criteria (RAD 1.3:
    /// "with a mean wind speed of at most 15 km/h"; UC-22 exception 22.0.E1).
    /// </summary>
    public const double WindLimit = 15;
}
