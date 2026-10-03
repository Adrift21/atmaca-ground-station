using System.Linq;
using System.Threading.Tasks;
using Volo.Abp;
using Volo.Abp.Domain.Services;
using Volo.Abp.Identity;

namespace Atmaca.GroundStation.Identity;

/// <summary>
/// UC-16 exception 16.0.E2: the last active Administrator cannot be deactivated, demoted or deleted.
/// </summary>
public class AdministratorGuard : DomainService
{
    private readonly IdentityUserManager _userManager;

    public AdministratorGuard(IdentityUserManager userManager)
    {
        _userManager = userManager;
    }

    /// <summary>
    /// Call before a change that takes the Administrator capacity away from <paramref name="user"/>
    /// (deactivation, removal of the role, deletion). Throws when no other active Administrator would remain.
    /// </summary>
    public async Task EnsureAnotherActiveAdministratorAsync(IdentityUser user)
    {
        if (!user.IsActive || !await _userManager.IsInRoleAsync(user, GroundStationRoles.Administrator))
        {
            return;
        }

        var administrators = await _userManager.GetUsersInRoleAsync(GroundStationRoles.Administrator);
        if (!administrators.Any(a => a.Id != user.Id && a.IsActive))
        {
            throw new BusinessException(GroundStationDomainErrorCodes.LastActiveAdministrator)
                .WithData("UserName", user.UserName);
        }
    }
}
