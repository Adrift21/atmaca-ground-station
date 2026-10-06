using System;
using System.Linq;
using System.Threading.Tasks;
using System.Web;
using Atmaca.GroundStation.Identity;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Account;
using Volo.Abp.Emailing;
using Volo.Abp.Identity;
using Volo.Abp.Modularity;
using Volo.Abp.SettingManagement;
using Xunit;

namespace Atmaca.GroundStation.Users;

/// <summary>"Forgot password?" on the login page (UC-15 alternative flow, report change R2).</summary>
public abstract class PasswordResetByEmailTests<TStartupModule> : GroundStationApplicationTestBase<TStartupModule>
    where TStartupModule : IAbpModule
{
    private readonly IAccountAppService _accountAppService;
    private readonly PasswordResetEmail _passwordResetEmail;
    private readonly ISettingManager _settingManager;
    private readonly IdentityUserManager _userManager;
    private readonly TestEmailSender _emailSender;

    protected PasswordResetByEmailTests()
    {
        _accountAppService = GetRequiredService<IAccountAppService>();
        _passwordResetEmail = GetRequiredService<PasswordResetEmail>();
        _settingManager = GetRequiredService<ISettingManager>();
        _userManager = GetRequiredService<IdentityUserManager>();
        _emailSender = GetRequiredService<TestEmailSender>();
    }

    private static SendPasswordResetCodeDto Request(string email) =>
        new() { Email = email, AppName = "MVC" };

    /// <summary>What an administrator enters under Settings › Emailing.</summary>
    private async Task SetUpEmailServerAsync()
    {
        await _settingManager.SetGlobalAsync(EmailSettingNames.Smtp.Host, "smtp.example.org");
        await _settingManager.SetGlobalAsync(EmailSettingNames.DefaultFromAddress, "ground-station@example.org");
        await _settingManager.SetGlobalAsync(EmailSettingNames.Smtp.UserName, "ground-station@example.org");
        await _settingManager.SetGlobalAsync(EmailSettingNames.Smtp.Password, "app-password");
    }

    [Fact]
    public async Task Without_An_Email_Server_Users_Ask_An_Administrator()
    {
        (await _passwordResetEmail.IsAvailableAsync()).ShouldBeFalse("ABP's default 127.0.0.1 must not count as set up");

        var exception = await Should.ThrowAsync<UserFriendlyException>(
            () => _accountAppService.SendPasswordResetCodeAsync(Request("kaan@atmaca.local")));

        exception.Code.ShouldBe(GroundStationDomainErrorCodes.PasswordResetByEmailUnavailable);
        exception.Message.ShouldStartWith("Password reset by e-mail is not set up.");
        _emailSender.Sent.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_Server_Without_Login_Needs_Default_Credentials()
    {
        // ABP's SMTP sender throws without a user name unless "Use default credentials" is ticked.
        await _settingManager.SetGlobalAsync(EmailSettingNames.Smtp.Host, "relay.example.org");
        await _settingManager.SetGlobalAsync(EmailSettingNames.DefaultFromAddress, "ground-station@example.org");
        (await _passwordResetEmail.IsAvailableAsync()).ShouldBeFalse();

        await _settingManager.SetGlobalAsync(EmailSettingNames.Smtp.UseDefaultCredentials, "true");
        (await _passwordResetEmail.IsAvailableAsync()).ShouldBeTrue();
    }

    [Fact]
    public async Task A_Failed_Delivery_Gives_A_Message_Instead_Of_An_Error_Page()
    {
        await SetUpEmailServerAsync();
        _emailSender.FailNext = true;

        var exception = await Should.ThrowAsync<UserFriendlyException>(
            () => _accountAppService.SendPasswordResetCodeAsync(Request("kaan@atmaca.local")));

        exception.Code.ShouldBe(GroundStationDomainErrorCodes.PasswordResetEmailFailed);
        exception.Message.ShouldStartWith("The e-mail could not be sent.");
    }

    [Fact]
    public async Task Only_Active_Accounts_Get_A_Link_And_The_Answer_Does_Not_Tell()
    {
        await SetUpEmailServerAsync();
        (await _passwordResetEmail.IsAvailableAsync()).ShouldBeTrue();

        // Unknown address and deactivated account ("test"): no error, no e-mail.
        await _accountAppService.SendPasswordResetCodeAsync(Request("nobody@example.org"));
        await _accountAppService.SendPasswordResetCodeAsync(Request("test@atmaca.local"));
        _emailSender.Sent.ShouldBeEmpty();

        await _accountAppService.SendPasswordResetCodeAsync(Request("kaan@atmaca.local"));

        var mail = _emailSender.Sent.ShouldHaveSingleItem();
        mail.To.Single().Address.ShouldBe("kaan@atmaca.local");
        mail.From!.Address.ShouldBe("ground-station@example.org");
        mail.From.DisplayName.ShouldBe("ATMACA Ground Station");
        mail.Body.ShouldContain("Account/ResetPassword?userId=");
    }

    [Fact]
    public async Task The_Link_Sets_An_Own_Password_And_Ends_A_Temporary_One()
    {
        await SetUpEmailServerAsync();
        await _accountAppService.SendPasswordResetCodeAsync(Request("ali@atmaca.local"));
        var link = _emailSender.Sent.ShouldHaveSingleItem().Body;

        // The page /Account/ResetPassword passes userId and resetToken of the link to the service.
        var query = HttpUtility.ParseQueryString(HttpUtility.HtmlDecode(link[(link.IndexOf('?') + 1)..].Split('"')[0]));
        var userId = Guid.Parse(query["userId"]!);
        var resetToken = query["resetToken"]!;
        (await _accountAppService.VerifyPasswordResetTokenAsync(
            new VerifyPasswordResetTokenInput { UserId = userId, ResetToken = resetToken })).ShouldBeTrue();

        await Task.Delay(20);
        await _accountAppService.ResetPasswordAsync(
            new ResetPasswordDto { UserId = userId, ResetToken = resetToken, Password = "AliOwn123*" });

        await WithUnitOfWorkAsync(async () =>
        {
            var ali = await _userManager.GetByIdAsync(userId);
            ali.UserName.ShouldBe("ali");
            (await _userManager.CheckPasswordAsync(ali, "AliOwn123*")).ShouldBeTrue();
            ali.MustChangePassword().ShouldBeFalse("the demo account had a temporary password");
        });
    }
}
