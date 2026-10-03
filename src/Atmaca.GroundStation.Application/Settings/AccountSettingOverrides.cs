using Volo.Abp.Account.Settings;
using Volo.Abp.Settings;

namespace Atmaca.GroundStation.Settings;

/// <summary>
/// Accounts are created by an Administrator only (UC-16), so the login page offers no self-registration.
/// Lives in the application layer because the account settings are defined by ABP's Account application module.
/// </summary>
public class AccountSettingOverrides : SettingDefinitionProvider
{
    public override void Define(ISettingDefinitionContext context)
    {
        var selfRegistration = context.GetOrNull(AccountSettingNames.IsSelfRegistrationEnabled);
        if (selfRegistration != null)
        {
            selfRegistration.DefaultValue = "false";
        }
    }
}
