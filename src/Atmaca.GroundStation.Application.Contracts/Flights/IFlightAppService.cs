using System.Threading.Tasks;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;

namespace Atmaca.GroundStation.Flights;

public interface IFlightAppService : IApplicationService
{
    Task<PagedResultDto<FlightListItemDto>> GetListAsync(GetFlightListInput input);

    Task<FlightFilterOptionsDto> GetFilterOptionsAsync();
}
