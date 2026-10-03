using System;
using Volo.Abp.Data;
using Volo.Abp.Identity;

namespace Atmaca.GroundStation.Identity;

/// <summary>
/// "GS forces a change at next login" (UC-16 alternative 16.2). ABP's own
/// <see cref="IdentityUser.ShouldChangePasswordOnNextLogin"/> cannot be used: the open-source sign-in manager then
/// refuses the login, and the page that would let the user change the password belongs to the commercial Account
/// module. Instead the time of the temporary password is kept in the user's extra properties; the requirement ends
/// as soon as the user changes the password (ABP updates <see cref="IdentityUser.LastPasswordChangeTime"/>).
/// </summary>
public static class TemporaryPasswordExtensions
{
    /// <summary>UTC ticks; a number, because ABP's JSON reader turns date-like strings into DateTime values.</summary>
    public const string PropertyName = "TemporaryPasswordSetAtTicks";

    /// <summary>Call after the temporary password has been set.</summary>
    public static void MarkPasswordAsTemporary(this IdentityUser user, DateTime utcNow)
    {
        user.SetProperty(PropertyName, utcNow.ToUniversalTime().Ticks);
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
