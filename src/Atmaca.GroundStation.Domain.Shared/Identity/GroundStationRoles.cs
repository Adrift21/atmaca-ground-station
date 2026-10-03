namespace Atmaca.GroundStation.Identity;

/// <summary>
/// The two roles of the ground station (RAD Table 40: User → Role Administrator or Analyst).
/// </summary>
public static class GroundStationRoles
{
    /// <summary>
    /// ABP's static "admin" role, shown as "Administrator". ABP grants it every permission on each seed run,
    /// so new permissions never need a manual grant.
    /// </summary>
    public const string Administrator = "admin";

    public const string Analyst = "Analyst";

    public static readonly string[] All = [Administrator, Analyst];
}
