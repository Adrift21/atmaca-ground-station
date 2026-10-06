using System;
using System.Threading.Tasks;
using Atmaca.GroundStation.Identity;
using Atmaca.GroundStation.Localization;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Volo.Abp;
using Volo.Abp.Account;
using Volo.Abp.Account.Emailing;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Identity;
using IdentityOptions = Microsoft.AspNetCore.Identity.IdentityOptions;

namespace Atmaca.GroundStation.Users;

/// <summary>
/// ABP's account service (login page, "Forgot password?") with the rules of the ground station for the password reset
/// by e-mail:
/// <list type="bullet">
/// <item>only offered when an SMTP server is set up (<see cref="PasswordResetEmail"/>), otherwise UC-16.2 applies;</item>
/// <item>the answer does not reveal whether an address belongs to an account (like UC-15 exception 15.0.E1), and
/// deactivated accounts get no link.</item>
/// </list>
/// </summary>
[Dependency(ReplaceServices = true)]
[ExposeServices(typeof(IAccountAppService), typeof(AccountAppService), typeof(GroundStationAccountAppService))]
public class GroundStationAccountAppService : AccountAppService
{
    private readonly PasswordResetEmail _passwordResetEmail;
    private readonly IStringLocalizer<GroundStationResource> _localizer;

    public GroundStationAccountAppService(
        IdentityUserManager userManager,
        IIdentityRoleRepository roleRepository,
        IAccountEmailer accountEmailer,
        IdentitySecurityLogManager identitySecurityLogManager,
        IOptions<IdentityOptions> identityOptions,
        PasswordResetEmail passwordResetEmail,
        IStringLocalizer<GroundStationResource> localizer)
        : base(userManager, roleRepository, accountEmailer, identitySecurityLogManager, identityOptions)
    {
        _passwordResetEmail = passwordResetEmail;
        _localizer = localizer;
    }

    public override async Task SendPasswordResetCodeAsync(SendPasswordResetCodeDto input)
    {
        if (!await _passwordResetEmail.IsAvailableAsync())
        {
            // User-friendly: ABP's page shows the message above the form (only reachable with a hand-made request,
            // because the page shows no form without a server).
            throw new UserFriendlyException(_localizer[GroundStationDomainErrorCodes.PasswordResetByEmailUnavailable],
                GroundStationDomainErrorCodes.PasswordResetByEmailUnavailable);
        }

        var user = await UserManager.FindByEmailAsync(input.Email);
        if (user == null || !user.IsActive)
        {
            // Same answer as for an existing account ("a link has been sent"), so the page cannot be used to find out
            // which addresses have accounts.
            Logger.LogInformation("Password reset requested for an address without an active account.");
            return;
        }

        var resetToken = await UserManager.GeneratePasswordResetTokenAsync(user);
        try
        {
            await AccountEmailer.SendPasswordResetLinkAsync(user, resetToken, input.AppName, input.ReturnUrl,
                input.ReturnUrlHash);
        }
        catch (Exception exception) when (exception is not UserFriendlyException)
        {
            // SMTP server unreachable or rejecting the login: the details are for the administrator (log), the user
            // gets a message instead of an error page.
            Logger.LogError(exception, "The password reset e-mail could not be sent.");
            throw new UserFriendlyException(_localizer[GroundStationDomainErrorCodes.PasswordResetEmailFailed],
                GroundStationDomainErrorCodes.PasswordResetEmailFailed);
        }
    }
}
