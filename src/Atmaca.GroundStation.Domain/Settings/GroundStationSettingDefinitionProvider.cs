using Volo.Abp.Emailing;
using Volo.Abp.Identity.Settings;
using Volo.Abp.Settings;
using Volo.Abp.Timing;

namespace Atmaca.GroundStation.Settings;

public class GroundStationSettingDefinitionProvider : SettingDefinitionProvider
{
    public override void Define(ISettingDefinitionContext context)
    {
        // Timestamps are stored in UTC; the team and the test fields are in Turkey.
        SetDefault(context, TimingSettingNames.TimeZone, "Europe/Istanbul");

        // UC-15 exception 15.0.E1: after 5 failed attempts the account is locked for 5 minutes.
        SetDefault(context, IdentitySettingNames.Lockout.AllowedForNewUsers, "true");
        SetDefault(context, IdentitySettingNames.Lockout.MaxFailedAccessAttempts, "5");
        SetDefault(context, IdentitySettingNames.Lockout.LockoutDuration, "300");

        // E-mail (password reset by e-mail): no server until an administrator enters one under Settings › Emailing.
        // ABP's defaults (127.0.0.1:25, noreply@abp.io) would look like a working setup; the other defaults suit the
        // usual submission port with STARTTLS and a login.
        SetDefault(context, EmailSettingNames.Smtp.Host, string.Empty);
        SetDefault(context, EmailSettingNames.Smtp.Port, "587");
        SetDefault(context, EmailSettingNames.Smtp.EnableSsl, "true");
        SetDefault(context, EmailSettingNames.Smtp.UseDefaultCredentials, "false");
        SetDefault(context, EmailSettingNames.DefaultFromAddress, string.Empty);
        SetDefault(context, EmailSettingNames.DefaultFromDisplayName, "ATMACA Ground Station");
    }

    private static void SetDefault(ISettingDefinitionContext context, string name, string value)
    {
        var setting = context.GetOrNull(name);
        if (setting != null)
        {
            setting.DefaultValue = value;
        }
    }
}
