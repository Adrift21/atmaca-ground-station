using System.Threading.Tasks;
using Atmaca.GroundStation.Identity;
using Atmaca.GroundStation.Permissions;
using Shouldly;
using Volo.Abp.Account.Settings;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Identity;
using Volo.Abp.Identity.Settings;
using Volo.Abp.PermissionManagement;
using Volo.Abp.Settings;
using Xunit;

namespace Atmaca.GroundStation.EntityFrameworkCore.Domains;

[Collection(GroundStationTestConsts.CollectionDefinitionName)]
public class RoleAndSettingSeedTests : GroundStationEntityFrameworkCoreTestBase
{
    private readonly IPermissionGrantRepository _grantRepository;
    private readonly IdentityRoleManager _roleManager;
    private readonly ISettingProvider _settingProvider;

    public RoleAndSettingSeedTests()
    {
        _grantRepository = GetRequiredService<IPermissionGrantRepository>();
        _roleManager = GetRequiredService<IdentityRoleManager>();
        _settingProvider = GetRequiredService<ISettingProvider>();
    }

    private Task<PermissionGrant?> AnalystGrantAsync(string permission) =>
        _grantRepository.FindAsync(permission, RolePermissionValueProvider.ProviderName, GroundStationRoles.Analyst);

    [Fact]
    public async Task Analyst_Role_Is_Static_And_Has_The_Analysis_Permissions_Only()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var analyst = await _roleManager.FindByNameAsync(GroundStationRoles.Analyst);
            analyst.ShouldNotBeNull();
            analyst.IsStatic.ShouldBeTrue();

            (await AnalystGrantAsync(GroundStationPermissions.Flights.Upload)).ShouldNotBeNull();
            (await AnalystGrantAsync(GroundStationPermissions.TestSessions.Manage)).ShouldNotBeNull();
            (await AnalystGrantAsync(GroundStationPermissions.ParameterSets.Default)).ShouldNotBeNull();

            // Administrator only: pilots and users (mock-up "*"), set editing, scripts, deleting logs.
            (await AnalystGrantAsync(GroundStationPermissions.Pilots.Default)).ShouldBeNull();
            (await AnalystGrantAsync(GroundStationPermissions.ParameterSets.Edit)).ShouldBeNull();
            (await AnalystGrantAsync(GroundStationPermissions.Scripts.Generate)).ShouldBeNull();
            (await AnalystGrantAsync(GroundStationPermissions.Flights.Delete)).ShouldBeNull();
            (await AnalystGrantAsync(IdentityPermissions.Users.Default)).ShouldBeNull();
        });
    }

    [Fact]
    public async Task Login_Settings_Follow_UC_15_And_UC_16()
    {
        (await _settingProvider.GetAsync<int>(IdentitySettingNames.Lockout.MaxFailedAccessAttempts)).ShouldBe(5);
        (await _settingProvider.GetAsync<int>(IdentitySettingNames.Lockout.LockoutDuration)).ShouldBe(300);
        (await _settingProvider.IsTrueAsync(AccountSettingNames.IsSelfRegistrationEnabled)).ShouldBeFalse();
    }
}
