using System;
using System.Threading.Tasks;
using Atmaca.GroundStation.Permissions;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Guids;
using Volo.Abp.Identity;
using Volo.Abp.PermissionManagement;
using static Microsoft.AspNetCore.Identity.AbpIdentityResultExtensions;

namespace Atmaca.GroundStation.Identity;

/// <summary>
/// Makes sure both roles exist and grants the Analyst permissions. Only adds missing grants, so changes made
/// by an Administrator are kept. The "admin" role gets all permissions from ABP's own permission seed.
/// </summary>
public class GroundStationRoleSeeder : ITransientDependency
{
    private readonly IdentityRoleManager _roleManager;
    private readonly IPermissionDataSeeder _permissionDataSeeder;
    private readonly IGuidGenerator _guidGenerator;

    public GroundStationRoleSeeder(
        IdentityRoleManager roleManager,
        IPermissionDataSeeder permissionDataSeeder,
        IGuidGenerator guidGenerator)
    {
        _roleManager = roleManager;
        _permissionDataSeeder = permissionDataSeeder;
        _guidGenerator = guidGenerator;
    }

    public async Task SeedAsync(Guid? tenantId)
    {
        foreach (var roleName in GroundStationRoles.All)
        {
            if (await _roleManager.FindByNameAsync(roleName) == null)
            {
                // Same flags as ABP's admin role: cannot be renamed or deleted, visible to other users.
                var role = new IdentityRole(_guidGenerator.Create(), roleName, tenantId)
                {
                    IsStatic = true,
                    IsPublic = true
                };
                (await _roleManager.CreateAsync(role)).CheckErrors();
            }
        }

        await _permissionDataSeeder.SeedAsync(
            RolePermissionValueProvider.ProviderName,
            GroundStationRoles.Analyst,
            GroundStationPermissions.AnalystPermissions,
            tenantId);
    }
}
