using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Volo.Abp.Identity.AspNetCore;
using Volo.Abp.Modularity;

namespace Atmaca.GroundStation;

[DependsOn(
    typeof(GroundStationApplicationModule),
    typeof(GroundStationDomainTestModule),
    typeof(AbpIdentityAspNetCoreModule) // token providers of the password reset by e-mail, as in the web application
)]
public class GroundStationApplicationTestModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        // Keys in memory: otherwise every test application creates and encrypts a key in the user profile.
        context.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
    }
}
