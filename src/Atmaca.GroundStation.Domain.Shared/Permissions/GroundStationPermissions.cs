namespace Atmaca.GroundStation.Permissions;

/// <summary>
/// Permissions per feature (definitions: GroundStationPermissionDefinitionProvider). Kept in Domain.Shared so
/// that the role seed in the domain layer can grant them. The Administrator role ("admin") gets every
/// permission; the Analyst role gets <see cref="AnalystPermissions"/>.
/// </summary>
public static class GroundStationPermissions
{
    public const string GroupName = "GroundStation";

    public static class Flights
    {
        public const string Default = GroupName + ".Flights";
        public const string Upload = Default + ".Upload";
        public const string Edit = Default + ".Edit";
        public const string Delete = Default + ".Delete";
        public const string Export = Default + ".Export";
    }

    public static class TestSessions
    {
        public const string Default = GroupName + ".TestSessions";
        public const string Manage = Default + ".Manage";
    }

    public static class ParameterSets
    {
        public const string Default = GroupName + ".ParameterSets";
        public const string Edit = Default + ".Edit";
    }

    public static class Scripts
    {
        public const string Generate = GroupName + ".Scripts.Generate";
    }

    public static class Pilots
    {
        public const string Default = GroupName + ".Pilots";
        public const string Manage = Default + ".Manage";
    }

    /// <summary>
    /// Analyst: flights, analysis, sessions and export (CLAUDE.md "Roles"); parameter sets read-only.
    /// Pilots, users, deleting logs, editing sets and generating scripts stay with the Administrator.
    /// </summary>
    public static string[] AnalystPermissions { get; } =
    [
        Flights.Default,
        Flights.Upload,
        Flights.Edit,
        Flights.Export,
        TestSessions.Default,
        TestSessions.Manage,
        ParameterSets.Default
    ];
}
