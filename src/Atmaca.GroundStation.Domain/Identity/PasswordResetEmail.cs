using System.Threading.Tasks;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Emailing;
using Volo.Abp.Settings;

namespace Atmaca.GroundStation.Identity;

/// <summary>
/// Password reset by e-mail ("Forgot password?") is offered once an administrator has entered an SMTP server and a
/// sender address under Settings › Emailing; until then users ask an administrator for a temporary password (UC-16.2).
/// </summary>
public class PasswordResetEmail : ITransientDependency
{
    private readonly ISettingProvider _settingProvider;

    public PasswordResetEmail(ISettingProvider settingProvider)
    {
        _settingProvider = settingProvider;
    }

    public async Task<bool> IsAvailableAsync()
    {
        if (string.IsNullOrWhiteSpace(await _settingProvider.GetOrNullAsync(EmailSettingNames.Smtp.Host))
            || string.IsNullOrWhiteSpace(await _settingProvider.GetOrNullAsync(EmailSettingNames.DefaultFromAddress)))
        {
            return false;
        }

        // ABP's SMTP sender needs a user name unless "Use default credentials" is ticked (server without login).
        return await _settingProvider.IsTrueAsync(EmailSettingNames.Smtp.UseDefaultCredentials)
               || !string.IsNullOrWhiteSpace(await _settingProvider.GetOrNullAsync(EmailSettingNames.Smtp.UserName));
    }
}
