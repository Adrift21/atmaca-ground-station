using Atmaca.GroundStation.Localization;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Localization;

namespace Atmaca.GroundStation.Permissions;

public class GroundStationPermissionDefinitionProvider : PermissionDefinitionProvider
{
    public override void Define(IPermissionDefinitionContext context)
    {
        var group = context.AddGroup(GroundStationPermissions.GroupName, L("Permission:GroundStation"));

        var flights = group.AddPermission(GroundStationPermissions.Flights.Default, L("Permission:Flights"));
        flights.AddChild(GroundStationPermissions.Flights.Upload, L("Permission:Flights.Upload"));
        flights.AddChild(GroundStationPermissions.Flights.Edit, L("Permission:Flights.Edit"));
        flights.AddChild(GroundStationPermissions.Flights.Delete, L("Permission:Flights.Delete"));
        flights.AddChild(GroundStationPermissions.Flights.Export, L("Permission:Flights.Export"));

        var sessions = group.AddPermission(GroundStationPermissions.TestSessions.Default, L("Permission:TestSessions"));
        sessions.AddChild(GroundStationPermissions.TestSessions.Manage, L("Permission:TestSessions.Manage"));

        var parameterSets = group.AddPermission(GroundStationPermissions.ParameterSets.Default, L("Permission:ParameterSets"));
        parameterSets.AddChild(GroundStationPermissions.ParameterSets.Edit, L("Permission:ParameterSets.Edit"));
        parameterSets.AddChild(GroundStationPermissions.Scripts.Generate, L("Permission:Scripts.Generate"));

        var pilots = group.AddPermission(GroundStationPermissions.Pilots.Default, L("Permission:Pilots"));
        pilots.AddChild(GroundStationPermissions.Pilots.Manage, L("Permission:Pilots.Manage"));
    }

    private static LocalizableString L(string name)
    {
        return LocalizableString.Create<GroundStationResource>(name);
    }
}
