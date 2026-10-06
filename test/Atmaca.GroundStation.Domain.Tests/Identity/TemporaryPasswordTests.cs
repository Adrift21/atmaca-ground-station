using System;
using Shouldly;
using Volo.Abp.Identity;
using Xunit;

namespace Atmaca.GroundStation.Identity;

public class TemporaryPasswordTests
{
    private static IdentityUser NewUser() => new(Guid.NewGuid(), "ali", "ali@atmaca.local");

    [Fact]
    public void Without_A_Temporary_Password_Nothing_Is_Required()
    {
        NewUser().MustChangePassword().ShouldBeFalse();
    }

    [Fact]
    public void Temporary_Password_Must_Be_Changed_Until_The_User_Sets_An_Own_One()
    {
        var user = NewUser();
        var setAt = new DateTime(2026, 11, 20, 10, 0, 0, DateTimeKind.Utc);
        user.SetLastPasswordChangeTime(setAt);           // ABP stores the time of the reset itself …
        user.MarkPasswordAsTemporary();

        user.MustChangePassword().ShouldBeTrue();

        user.SetLastPasswordChangeTime(setAt.AddMinutes(5)); // … and again when the user changes the password.

        user.MustChangePassword().ShouldBeFalse();
    }

    [Fact]
    public void Only_Abp_Timestamps_Are_Compared()
    {
        // The caller's clock does not matter: a reset at an "old" time is still a temporary password.
        var user = NewUser();
        user.SetLastPasswordChangeTime(new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        user.MarkPasswordAsTemporary();

        user.MustChangePassword().ShouldBeTrue();
    }

    [Fact]
    public void Abp_Flag_Is_Not_Used()
    {
        var user = NewUser();
        user.MarkPasswordAsTemporary();

        // The open-source sign-in manager would refuse the login if this were true.
        user.ShouldChangePasswordOnNextLogin.ShouldBeFalse();
    }
}
