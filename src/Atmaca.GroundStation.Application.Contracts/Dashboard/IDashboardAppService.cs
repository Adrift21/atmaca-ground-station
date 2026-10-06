using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace Atmaca.GroundStation.Dashboard;

public interface IDashboardAppService : IApplicationService
{
    /// <param name="includeSynthetic">Also count demo data and normalized CSV imports (shown as DEMO).</param>
    Task<DashboardDto> GetAsync(bool includeSynthetic = false);
}
