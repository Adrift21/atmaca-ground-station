using System;
using System.Threading.Tasks;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;

namespace Atmaca.GroundStation.Users;

/// <summary>
/// User accounts with exactly one of the roles Administrator or Analyst (UC-16). A deleted account disappears
/// from the lists (ABP soft delete); uploads and generated scripts keep showing their author.
/// </summary>
public interface IUserAccountAppService : IApplicationService
{
    Task<ListResultDto<UserAccountDto>> GetListAsync();

    Task<UserAccountDto> GetAsync(Guid id);

    Task<UserAccountDto> CreateAsync(CreateUserAccountDto input);

    Task<UserAccountDto> UpdateAsync(Guid id, UpdateUserAccountDto input);

    Task ResetPasswordAsync(Guid id, ResetUserPasswordDto input);

    /// <summary>Not allowed for the own account and for the last active Administrator.</summary>
    Task DeleteAsync(Guid id);
}
