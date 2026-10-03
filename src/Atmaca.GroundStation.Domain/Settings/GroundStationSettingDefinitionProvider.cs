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
