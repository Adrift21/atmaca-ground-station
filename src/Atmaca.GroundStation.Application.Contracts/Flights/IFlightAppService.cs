using System;
using System.Threading.Tasks;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;

namespace Atmaca.GroundStation.Flights;

public interface IFlightAppService : IApplicationService
{
    Task<PagedResultDto<FlightListItemDto>> GetListAsync(GetFlightListInput input);

    Task<FlightFilterOptionsDto> GetFilterOptionsAsync();

    /// <summary>UC-20: the analysis page of the flight with this number.</summary>
    Task<FlightAnalysisDto> GetAnalysisAsync(int number);

    /// <summary>UC-20 20.2: statistics of the samples between two flight times (seconds since the arming).</summary>
    Task<FlightSegmentStatisticsDto?> GetSegmentStatisticsAsync(Guid id, double from, double to);

    /// <summary>UC-20 step 7. Returns the saved values (trimmed, tags without duplicates).</summary>
    Task<UpdateFlightNotesDto> UpdateNotesAsync(Guid id, UpdateFlightNotesDto input);
}
