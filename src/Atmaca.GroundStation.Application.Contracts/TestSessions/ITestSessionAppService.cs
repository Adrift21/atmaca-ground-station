using System.Threading.Tasks;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;

namespace Atmaca.GroundStation.TestSessions;

public interface ITestSessionAppService : IApplicationService
{
    /// <summary>All sessions, newest first.</summary>
    Task<ListResultDto<TestSessionListItemDto>> GetListAsync();
}
