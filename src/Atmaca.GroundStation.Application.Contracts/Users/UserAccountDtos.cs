using System;
using System.ComponentModel.DataAnnotations;
using Volo.Abp.Auditing;
using Volo.Abp.Identity;
using Volo.Abp.Validation;

namespace Atmaca.GroundStation.Users;

/// <summary>A ground-station account as listed on the Users page (UC-16).</summary>
public class UserAccountDto
{
    public Guid Id { get; set; }

    public string UserName { get; set; } = string.Empty;

    public string? Name { get; set; }

    public string? Surname { get; set; }

    public string Email { get; set; } = string.Empty;

    /// <summary>One of <c>GroundStationRoles.All</c>, or null when the account has neither role.</summary>
    public string? Role { get; set; }

    public bool IsActive { get; set; }

    public bool IsLockedOut { get; set; }

    /// <summary>The user still has a temporary password (UC-16 alternative 16.2).</summary>
    public bool MustChangePassword { get; set; }
}

public class UpdateUserAccountDto
{
    [DynamicStringLength(typeof(IdentityUserConsts), nameof(IdentityUserConsts.MaxNameLength))]
    public string? Name { get; set; }

    [DynamicStringLength(typeof(IdentityUserConsts), nameof(IdentityUserConsts.MaxSurnameLength))]
    public string? Surname { get; set; }

    [Required]
    [EmailAddress]
    [DynamicStringLength(typeof(IdentityUserConsts), nameof(IdentityUserConsts.MaxEmailLength))]
    public string Email { get; set; } = string.Empty;

    /// <summary>"admin" (Administrator) or "Analyst".</summary>
    [Required]
    public string Role { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;
}

public class CreateUserAccountDto : UpdateUserAccountDto
{
    [Required]
    [DynamicStringLength(typeof(IdentityUserConsts), nameof(IdentityUserConsts.MaxUserNameLength))]
    public string UserName { get; set; } = string.Empty;

    /// <summary>Initial password; the user must change it at the first login.</summary>
    [Required]
    [DisableAuditing]
    [DynamicStringLength(typeof(IdentityUserConsts), nameof(IdentityUserConsts.MaxPasswordLength))]
    public string Password { get; set; } = string.Empty;
}

public class ResetUserPasswordDto
{
    /// <summary>Temporary password; the user must change it at the next login (UC-16 alternative 16.2).</summary>
    [Required]
    [DisableAuditing]
    [DynamicStringLength(typeof(IdentityUserConsts), nameof(IdentityUserConsts.MaxPasswordLength))]
    public string NewPassword { get; set; } = string.Empty;
}
