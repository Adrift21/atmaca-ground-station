using System;
using Volo.Abp.Data;
using Volo.Abp.Identity;

namespace Atmaca.GroundStation.Identity;

/// <summary>
/// "GS forces a change at next login" (UC-16 alternative 16.2). ABP's own
/// <see cref="IdentityUser.ShouldChangePasswordOnNextLogin"/> cannot be used: the open-source sign-in manager then
/// refuses the login, and the page that would let the user change the password belongs to the commercial Account
/// module. Instead the password change that set the temporary password is remembered in the user's extra properties
/// (ABP's own <see cref="IdentityUser.LastPasswordChangeTime"/> at that moment); the requirement ends as soon as ABP
/// records a later change, i.e. the user set an own password. Only ABP's timestamps are compared, so the result does
/// not depend on which clock the caller uses.
/// </summary>
public static class TemporaryPasswordExtensions
{
    /// <summary>UTC ticks; a number, because ABP's JSON reader turns date-like strings into DateTime values.</summary>
    public const string PropertyName = "TemporaryPasswordSetAtTicks";

    /// <summary>Call right after the temporary password has been set (create, reset).</summary>
    public static void MarkPasswordAsTemporary(this IdentityUser user)
    {
        user.SetProperty(PropertyName, user.LastPasswordChangeTime?.UtcTicks ?? 0L);
    }

    public static bool MustChangePassword(this IdentityUser user)
    {
        var ticks = user.GetProperty<long?>(PropertyName);
        if (ticks == null)
        {
            return false;
        }

        return user.LastPasswordChangeTime == null || user.LastPasswordChangeTime.Value.UtcTicks <= ticks.Value;
    }
}
