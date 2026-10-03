using System;
using System.Linq;
using System.Threading.Tasks;
using Atmaca.GroundStation.Identity;
using Microsoft.Extensions.Options;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Identity;
using IdentityOptions = Microsoft.AspNetCore.Identity.IdentityOptions;

namespace Atmaca.GroundStation.Users;

/// <summary>
/// ABP's own user service (HTTP API /api/identity/users and the page /identity/users) with the rule of
/// UC-16 exception 16.0.E2, so that the last active Administrator cannot be removed by any path.
/// </summary>
[Dependency(ReplaceServices = true)]
[ExposeServices(typeof(IIdentityUserAppService), typeof(IdentityUserAppService), typeof(GroundStationIdentityUserAppService))]
public class GroundStationIdentityUserAppService : IdentityUserAppService
{
    private readonly AdministratorGuard _administratorGuard;

    public GroundStationIdentityUserAppService(
        IdentityUserManager userManager,
        IIdentityUserRepository userRepository,
        IIdentityRoleRepository roleRepository,
        IOptions<IdentityOptions> identityOptions,
        IPermissionChecker permissionChecker,
        AdministratorGuard administratorGuard)
        : base(userManager, userRepository, roleRepository, identityOptions, permissionChecker)
    {
        _administratorGuard = administratorGuard;
    }

    public override async Task<IdentityUserDto> UpdateAsync(Guid id, IdentityUserUpdateDto input)
    {
        var removesAdministrator = input.RoleNames != null && !input.RoleNames.Contains(GroundStationRoles.Administrator);
        if (!input.IsActive || removesAdministrator)
        {
            await _administratorGuard.EnsureAnotherActiveAdministratorAsync(await UserManager.GetByIdAsync(id));
        }

        return await base.UpdateAsync(id, input);
    }

    public override async Task UpdateRolesAsync(Guid id, IdentityUserUpdateRolesDto input)
    {
        if (!input.RoleNames.Contains(GroundStationRoles.Administrator))
        {
            await _administratorGuard.EnsureAnotherActiveAdministratorAsync(await UserManager.GetByIdAsync(id));
        }

        await base.UpdateRolesAsync(id, input);
    }

    public override async Task DeleteAsync(Guid id)
    {
        var user = await UserManager.FindByIdAsync(id.ToString());
        if (user != null)
        {
            await _administratorGuard.EnsureAnotherActiveAdministratorAsync(user);
        }

        await base.DeleteAsync(id);
    }
}
