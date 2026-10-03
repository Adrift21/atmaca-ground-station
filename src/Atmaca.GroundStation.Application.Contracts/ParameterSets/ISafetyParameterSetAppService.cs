using System.Threading.Tasks;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;

namespace Atmaca.GroundStation.ParameterSets;

public interface ISafetyParameterSetAppService : IApplicationService
{
    /// <summary>The latest version of every set: owner sets first, then by name.</summary>
    Task<ListResultDto<SafetyParameterSetListItemDto>> GetListAsync();
}
