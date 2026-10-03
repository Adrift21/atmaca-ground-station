using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace Atmaca.GroundStation.Dashboard;

public interface IDashboardAppService : IApplicationService
{
    Task<DashboardDto> GetAsync();
}
