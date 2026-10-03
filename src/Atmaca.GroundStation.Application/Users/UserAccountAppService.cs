using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Atmaca.GroundStation.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Identity;
using static Microsoft.AspNetCore.Identity.AbpIdentityResultExtensions;
using IdentityOptions = Microsoft.AspNetCore.Identity.IdentityOptions;

namespace Atmaca.GroundStation.Users;

[Authorize(IdentityPermissions.Users.Default)]
public class UserAccountAppService : GroundStationAppService, IUserAccountAppService
{
    private readonly IdentityUserManager _userManager;
    private readonly IIdentityUserRepository _userRepository;
    private readonly AdministratorGuard _administratorGuard;
    private readonly IOptions<IdentityOptions> _identityOptions;

    public UserAccountAppService(
        IdentityUserManager userManager,
        IIdentityUserRepository userRepository,
        AdministratorGuard administratorGuard,
        IOptions<IdentityOptions> identityOptions)
    {
        _userManager = userManager;
        _userRepository = userRepository;
        _administratorGuard = administratorGuard;
        _identityOptions = identityOptions;
    }

    public async Task<ListResultDto<UserAccountDto>> GetListAsync()
    {
        // A team of a few people: one role query per user is fine.
        var users = await _userRepository.GetListAsync(sorting: nameof(IdentityUser.UserName));
        var items = new List<UserAccountDto>();
        foreach (var user in users)
        {
            items.Add(await MapAsync(user));
        }

        return new ListResultDto<UserAccountDto>(items
            .OrderByDescending(u => u.IsActive)
            .ThenBy(u => u.Role == GroundStationRoles.Administrator ? 0 : 1)
            .ThenBy(u => u.Name ?? u.UserName)
            .ToList());
    }

    public async Task<UserAccountDto> GetAsync(Guid id)
    {
        return await MapAsync(await _userManager.GetByIdAsync(id));
    }

    [Authorize(IdentityPermissions.Users.Create)]
    public async Task<UserAccountDto> CreateAsync(CreateUserAccountDto input)
    {
        CheckRole(input.Role);
        await _identityOptions.SetAsync();

        var user = new IdentityUser(GuidGenerator.Create(), input.UserName, input.Email, CurrentTenant.Id)
        {
            Name = input.Name,
            Surname = input.Surname
        };
        user.SetIsActive(input.IsActive);

        (await _userManager.CreateAsync(user, input.Password)).CheckErrors();
        user.MarkPasswordAsTemporary(Clock.Now);
        (await _userManager.UpdateAsync(user)).CheckErrors();
        (await _userManager.SetRolesAsync(user, [input.Role])).CheckErrors();
        await CurrentUnitOfWork!.SaveChangesAsync();

        return await MapAsync(user);
    }

    [Authorize(IdentityPermissions.Users.Update)]
    public async Task<UserAccountDto> UpdateAsync(Guid id, UpdateUserAccountDto input)
    {
        CheckRole(input.Role);
        var user = await _userManager.GetByIdAsync(id);

        var isAdministrator = await _userManager.IsInRoleAsync(user, GroundStationRoles.Administrator);
        if (isAdministrator && (input.Role != GroundStationRoles.Administrator || !input.IsActive))
        {
            await _administratorGuard.EnsureAnotherActiveAdministratorAsync(user);
        }

        user.Name = input.Name;
        user.Surname = input.Surname;
        user.SetIsActive(input.IsActive);
        if (!string.Equals(user.Email, input.Email, StringComparison.OrdinalIgnoreCase))
        {
            (await _userManager.SetEmailAsync(user, input.Email)).CheckErrors();
        }

        (await _userManager.UpdateAsync(user)).CheckErrors();
        (await _userManager.SetRolesAsync(user, [input.Role])).CheckErrors();
        await CurrentUnitOfWork!.SaveChangesAsync();

        return await MapAsync(user);
    }

    /// <summary>Sets a temporary password, forces a change at the next login and lifts a lockout.</summary>
    [Authorize(IdentityPermissions.Users.Update)]
    public async Task ResetPasswordAsync(Guid id, ResetUserPasswordDto input)
    {
        await _identityOptions.SetAsync();
        var user = await _userManager.GetByIdAsync(id);

        // Validate first: remove + add alone would leave the account without a password when the new one is
        // rejected and the unit of work has no transaction. Removing the password also renews the security stamp.
        foreach (var validator in _userManager.PasswordValidators)
        {
            (await validator.ValidateAsync(_userManager, user, input.NewPassword)).CheckErrors();
        }

        (await _userManager.RemovePasswordAsync(user)).CheckErrors();
        (await _userManager.AddPasswordAsync(user, input.NewPassword)).CheckErrors();
        user.MarkPasswordAsTemporary(Clock.Now);
        (await _userManager.UpdateAsync(user)).CheckErrors();
        (await _userManager.SetLockoutEndDateAsync(user, null)).CheckErrors();
        (await _userManager.ResetAccessFailedCountAsync(user)).CheckErrors();
    }

    [Authorize(IdentityPermissions.Users.Delete)]
    public async Task DeleteAsync(Guid id)
    {
        if (CurrentUser.Id == id)
        {
            throw new BusinessException(GroundStationDomainErrorCodes.CannotDeleteOwnAccount);
        }

        var user = await _userManager.GetByIdAsync(id);
        await _administratorGuard.EnsureAnotherActiveAdministratorAsync(user);

        // ABP soft delete: uploads and scripts keep the author's id and still resolve to the name.
        (await _userManager.DeleteAsync(user)).CheckErrors();
    }

    private static void CheckRole(string role)
    {
        if (!GroundStationRoles.All.Contains(role))
        {
            throw new BusinessException(GroundStationDomainErrorCodes.UnknownRole).WithData("Role", role);
        }
    }

    private async Task<UserAccountDto> MapAsync(IdentityUser user)
    {
        var roles = await _userManager.GetRolesAsync(user);
        return new UserAccountDto
        {
            Id = user.Id,
            UserName = user.UserName,
            Name = user.Name,
            Surname = user.Surname,
            Email = user.Email,
            Role = GroundStationRoles.All.FirstOrDefault(roles.Contains),
            IsActive = user.IsActive,
            IsLockedOut = user.LockoutEnd.HasValue && user.LockoutEnd.Value > DateTimeOffset.UtcNow,
            MustChangePassword = user.MustChangePassword()
        };
    }
}
