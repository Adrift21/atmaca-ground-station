using System.Threading.Tasks;
using Atmaca.GroundStation.Localization;
using Atmaca.GroundStation.Permissions;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Identity;
using Volo.Abp.Identity.Blazor;
using Volo.Abp.SettingManagement.Blazor.Menus;
using Volo.Abp.UI.Navigation;

namespace Atmaca.GroundStation.Blazor.Menus;

/// <summary>
/// Main menu of the mock-ups: Dashboard, Flights, Test Sessions, Safety Parameters and an
/// Administration section (Pilots, Users, then ABP's Settings). The roles are fixed (Administrator, Analyst),
/// so ABP's Identity pages (users with free role choice, roles) are not in the menu.
/// </summary>
public class GroundStationMenuContributor : IMenuContributor
{
    public async Task ConfigureMenuAsync(MenuConfigurationContext context)
    {
        if (context.Menu.Name == StandardMenus.Main)
        {
            await ConfigureMainMenuAsync(context);
        }
    }

    private static Task ConfigureMainMenuAsync(MenuConfigurationContext context)
    {
        var l = context.GetLocalizer<GroundStationResource>();

        context.Menu.AddItem(new ApplicationMenuItem(
            GroundStationMenus.Dashboard, l["Menu:Dashboard"], "/", icon: "fas fa-gauge-high", order: 1));

        context.Menu.AddItem(new ApplicationMenuItem(
                GroundStationMenus.Flights, l["Menu:Flights"], "/flights", icon: "fas fa-paper-plane", order: 2)
            .RequirePermissions(GroundStationPermissions.Flights.Default));

        context.Menu.AddItem(new ApplicationMenuItem(
                GroundStationMenus.TestSessions, l["Menu:TestSessions"], "/test-sessions", icon: "fas fa-clipboard-list", order: 3)
            .RequirePermissions(GroundStationPermissions.TestSessions.Default));

        context.Menu.AddItem(new ApplicationMenuItem(
                GroundStationMenus.SafetyParameters, l["Menu:SafetyParameters"], "/parameter-sets", icon: "fas fa-shield-halved", order: 4)
            .RequirePermissions(GroundStationPermissions.ParameterSets.Default));

        var administration = context.Menu.GetAdministration();
        administration.Order = 10;

        administration.TryRemoveMenuItem(IdentityMenuNames.GroupName);

        administration.AddItem(new ApplicationMenuItem(
                GroundStationMenus.Pilots, l["Menu:Pilots"], "/pilots", icon: "fas fa-id-card", order: 1)
            .RequirePermissions(GroundStationPermissions.Pilots.Default));

        administration.AddItem(new ApplicationMenuItem(
                GroundStationMenus.Users, l["Menu:Users"], "/users", icon: "fas fa-users", order: 2)
            .RequirePermissions(IdentityPermissions.Users.Default));

        administration.SetSubItemOrder(SettingManagementMenus.GroupName, 4);

        return Task.CompletedTask;
    }
}
