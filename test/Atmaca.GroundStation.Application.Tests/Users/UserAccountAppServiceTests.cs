using System;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Atmaca.GroundStation.Identity;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Data;
using Volo.Abp.Identity;
using Volo.Abp.Modularity;
using Volo.Abp.Security.Claims;
using Xunit;

namespace Atmaca.GroundStation.Users;

/// <summary>UC-16 against the demo accounts (admin, kaan, umut = Administrator; ali, supervisor, test = Analyst).</summary>
public abstract class UserAccountAppServiceTests<TStartupModule> : GroundStationApplicationTestBase<TStartupModule>
    where TStartupModule : IAbpModule
{
    private readonly IUserAccountAppService _userAccountAppService;
    private readonly IIdentityUserAppService _abpUserAppService;
    private readonly IdentityUserManager _userManager;

    protected UserAccountAppServiceTests()
    {
        _userAccountAppService = GetRequiredService<IUserAccountAppService>();
        _abpUserAppService = GetRequiredService<IIdentityUserAppService>();
        _userManager = GetRequiredService<IdentityUserManager>();
    }

    private async Task<UserAccountDto> GetUserAsync(string userName) =>
        (await _userAccountAppService.GetListAsync()).Items.Single(u => u.UserName == userName);

    [Fact]
    public async Task Demo_Accounts_Have_One_Of_The_Two_Roles()
    {
        var users = (await _userAccountAppService.GetListAsync()).Items;

        users.Single(u => u.UserName == "kaan").Role.ShouldBe(GroundStationRoles.Administrator);
        users.Single(u => u.UserName == "ali").Role.ShouldBe(GroundStationRoles.Analyst);
        users.Single(u => u.UserName == "ali").Name.ShouldBe("Ali Yağmur");
        users.Single(u => u.UserName == "test").IsActive.ShouldBeFalse();
        users.Where(u => u.UserName != "admin").ShouldAllBe(u => u.MustChangePassword);
        users.Last().UserName.ShouldBe("test");
    }

    [Fact]
    public async Task Create_Assigns_The_Role_And_Forces_A_Password_Change()
    {
        var created = await _userAccountAppService.CreateAsync(new CreateUserAccountDto
        {
            UserName = "observer",
            Name = "Field",
            Surname = "Observer",
            Email = "observer@atmaca.local",
            Password = "Obs3rver*",
            Role = GroundStationRoles.Analyst
        });

        created.Role.ShouldBe(GroundStationRoles.Analyst);
        created.IsActive.ShouldBeTrue();
        created.MustChangePassword.ShouldBeTrue();

        // ABP's own flag would block the login in the open-source sign-in manager (see TemporaryPasswordExtensions).
        await WithUnitOfWorkAsync(async () =>
            (await _userManager.GetByIdAsync(created.Id)).ShouldChangePasswordOnNextLogin.ShouldBeFalse());
    }

    [Fact]
    public async Task Email_Must_Be_Unique()
    {
        await Should.ThrowAsync<BusinessException>(() => _userAccountAppService.CreateAsync(new CreateUserAccountDto
        {
            UserName = "kaan2",
            Email = "kaan@atmaca.local",
            Password = "Kaan2pass*",
            Role = GroundStationRoles.Analyst
        }));
    }

    [Fact]
    public async Task Only_The_Two_Roles_Are_Accepted()
    {
        var ali = await GetUserAsync("ali");

        var exception = await Should.ThrowAsync<BusinessException>(() => _userAccountAppService.UpdateAsync(ali.Id,
            new UpdateUserAccountDto { Email = ali.Email, Role = "Guest", IsActive = true }));

        exception.Code.ShouldBe(GroundStationDomainErrorCodes.UnknownRole);
    }

    [Fact]
    public async Task The_Last_Active_Administrator_Cannot_Be_Deactivated_Or_Demoted()
    {
        var admin = await GetUserAsync("admin");
        var kaan = await GetUserAsync("kaan");
        var umut = await GetUserAsync("umut");

        // Two of three administrators may go …
        await _userAccountAppService.UpdateAsync(admin.Id, Update(admin, isActive: false));
        await _userAccountAppService.UpdateAsync(umut.Id, Update(umut, role: GroundStationRoles.Analyst));

        // … the last one may not (UC-16 16.0.E2), neither here nor through ABP's own user API.
        (await Should.ThrowAsync<BusinessException>(() =>
                _userAccountAppService.UpdateAsync(kaan.Id, Update(kaan, isActive: false))))
            .Code.ShouldBe(GroundStationDomainErrorCodes.LastActiveAdministrator);
        await Should.ThrowAsync<BusinessException>(() =>
            _userAccountAppService.UpdateAsync(kaan.Id, Update(kaan, role: GroundStationRoles.Analyst)));
        await Should.ThrowAsync<BusinessException>(() =>
            _abpUserAppService.UpdateRolesAsync(kaan.Id, new IdentityUserUpdateRolesDto { RoleNames = [GroundStationRoles.Analyst] }));
        await Should.ThrowAsync<BusinessException>(() => _abpUserAppService.DeleteAsync(kaan.Id));

        // Editing the last administrator without taking the role away is fine.
        var renamed = await _userAccountAppService.UpdateAsync(kaan.Id, Update(kaan, name: "Kaan"));
        renamed.Name.ShouldBe("Kaan");
        renamed.Role.ShouldBe(GroundStationRoles.Administrator);
    }

    [Fact]
    public async Task Reset_Password_Sets_A_Temporary_Password()
    {
        var ali = await GetUserAsync("ali");

        await _userAccountAppService.ResetPasswordAsync(ali.Id, new ResetUserPasswordDto { NewPassword = "Temp0rary*" });

        await WithUnitOfWorkAsync(async () =>
        {
            var user = await _userManager.GetByIdAsync(ali.Id);
            (await _userManager.CheckPasswordAsync(user, "Temp0rary*")).ShouldBeTrue();
            user.MustChangePassword().ShouldBeTrue();
            user.ShouldChangePasswordOnNextLogin.ShouldBeFalse();
        });

        // The requirement ends when the user chooses an own password (ABP sets LastPasswordChangeTime).
        await Task.Delay(20);
        await WithUnitOfWorkAsync(async () =>
        {
            var user = await _userManager.GetByIdAsync(ali.Id);
            (await _userManager.ChangePasswordAsync(user, "Temp0rary*", "AliOwn123*")).Succeeded.ShouldBeTrue();
        });
        await WithUnitOfWorkAsync(async () =>
            (await _userManager.GetByIdAsync(ali.Id)).MustChangePassword().ShouldBeFalse());
    }

    [Fact]
    public async Task Weak_Password_Is_Rejected_And_The_Old_One_Kept()
    {
        var ali = await GetUserAsync("ali");

        await Should.ThrowAsync<BusinessException>(() =>
            _userAccountAppService.ResetPasswordAsync(ali.Id, new ResetUserPasswordDto { NewPassword = "weak" }));

        await WithUnitOfWorkAsync(async () =>
        {
            var user = await _userManager.GetByIdAsync(ali.Id);
            (await _userManager.CheckPasswordAsync(user, GroundStationConsts.AdminPasswordDefaultValue)).ShouldBeTrue();
        });
    }

    [Fact]
    public async Task Deleted_Account_Leaves_The_List_But_Stays_In_The_Database()
    {
        var ali = await GetUserAsync("ali");

        await _userAccountAppService.DeleteAsync(ali.Id);

        (await _userAccountAppService.GetListAsync()).Items.ShouldNotContain(u => u.Id == ali.Id);
        await WithUnitOfWorkAsync(async () =>
        {
            (await _userManager.FindByIdAsync(ali.Id.ToString())).ShouldBeNull();

            // Soft delete: uploads and scripts of ali can still resolve the author.
            using (GetRequiredService<IDataFilter>().Disable<ISoftDelete>())
            {
                var deleted = await _userManager.FindByIdAsync(ali.Id.ToString());
                deleted.ShouldNotBeNull();
                deleted.UserName.ShouldBe("ali");
                deleted.IsDeleted.ShouldBeTrue();
            }
        });
    }

    [Fact]
    public async Task Own_Account_Cannot_Be_Deleted()
    {
        var kaan = await GetUserAsync("kaan");
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(AbpClaimTypes.UserId, kaan.Id.ToString()), new Claim(AbpClaimTypes.UserName, "kaan")]));

        using (GetRequiredService<ICurrentPrincipalAccessor>().Change(principal))
        {
            (await Should.ThrowAsync<BusinessException>(() => _userAccountAppService.DeleteAsync(kaan.Id)))
                .Code.ShouldBe(GroundStationDomainErrorCodes.CannotDeleteOwnAccount);
        }
    }

    [Fact]
    public async Task The_Last_Active_Administrator_Cannot_Be_Deleted()
    {
        var admin = await GetUserAsync("admin");
        var umut = await GetUserAsync("umut");
        var kaan = await GetUserAsync("kaan");

        await _userAccountAppService.DeleteAsync(admin.Id);
        await _userAccountAppService.UpdateAsync(umut.Id, Update(umut, isActive: false));

        (await Should.ThrowAsync<BusinessException>(() => _userAccountAppService.DeleteAsync(kaan.Id)))
            .Code.ShouldBe(GroundStationDomainErrorCodes.LastActiveAdministrator);
    }

    private static UpdateUserAccountDto Update(UserAccountDto user, bool? isActive = null, string? role = null,
        string? name = null) => new()
    {
        Name = name ?? user.Name,
        Surname = user.Surname,
        Email = user.Email,
        Role = role ?? user.Role!,
        IsActive = isActive ?? user.IsActive
    };
}
