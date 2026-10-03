namespace Atmaca.GroundStation.Pilots;

public static class PilotConsts
{
    public const int MaxNameLength = 64;

    /// <summary>
    /// Name shown instead of the real name when the pilot has no data consent or was erased (KVKK, UC-17),
    /// e.g. "Pilot #5".
    /// </summary>
    public const string AnonymousNameFormat = "Pilot #{0}";
}
