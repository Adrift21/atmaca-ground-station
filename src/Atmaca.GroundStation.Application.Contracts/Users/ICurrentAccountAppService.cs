using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace Atmaca.GroundStation.Users;

/// <summary>State of the signed-in user's own account.</summary>
public interface ICurrentAccountAppService : IApplicationService
{
    Task<CurrentAccountDto> GetAsync();
}

public class CurrentAccountDto
{
    /// <summary>A temporary password must be replaced before the ground station can be used (UC-16 16.2).</summary>
    public bool MustChangePassword { get; set; }
}
