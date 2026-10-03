using System.Threading.Tasks;
using Atmaca.GroundStation.Identity;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp.Identity;
using Volo.Abp.Users;

namespace Atmaca.GroundStation.Users;

[Authorize]
public class CurrentAccountAppService : GroundStationAppService, ICurrentAccountAppService
{
    private readonly IdentityUserManager _userManager;

    public CurrentAccountAppService(IdentityUserManager userManager)
    {
        _userManager = userManager;
    }

    public async Task<CurrentAccountDto> GetAsync()
    {
        var user = await _userManager.FindByIdAsync(CurrentUser.GetId().ToString());
        return new CurrentAccountDto { MustChangePassword = user?.MustChangePassword() ?? false };
    }
}
