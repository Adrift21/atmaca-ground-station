using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Atmaca.GroundStation.Permissions;
using Atmaca.GroundStation.Pilots;
using Atmaca.GroundStation.TestSessions;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Data;
using Volo.Abp.Domain.Repositories;

namespace Atmaca.GroundStation.Flights;

[Authorize(GroundStationPermissions.Flights.Default)]
public class FlightAppService : GroundStationAppService, IFlightAppService
{
    private readonly FlightListQuery _flightListQuery;
    private readonly IRepository<Pilot, Guid> _pilotRepository;
    private readonly IRepository<TestSession, Guid> _testSessionRepository;

    public FlightAppService(
        FlightListQuery flightListQuery,
        IRepository<Pilot, Guid> pilotRepository,
        IRepository<TestSession, Guid> testSessionRepository)
    {
        _flightListQuery = flightListQuery;
        _pilotRepository = pilotRepository;
        _testSessionRepository = testSessionRepository;
    }

    public async Task<PagedResultDto<FlightListItemDto>> GetListAsync(GetFlightListInput input)
    {
        var (totalCount, items) = await _flightListQuery.GetPageAsync(input, input.SkipCount, input.MaxResultCount);
        return new PagedResultDto<FlightListItemDto>(totalCount, items);
    }

    public async Task<FlightFilterOptionsDto> GetFilterOptionsAsync()
    {
        // Deleted pilots stay filterable: their flights still show who flew them.
        List<Pilot> allPilots;
        using (DataFilter.Disable<ISoftDelete>())
        {
            allPilots = await _pilotRepository.GetListAsync();
        }

        var pilots = allPilots
            .OrderBy(p => p.IsDeleted).ThenBy(p => p.IsErased).ThenBy(p => p.Type).ThenBy(p => p.DisplayName)
            .Select(p => new LookupDto
            {
                Id = p.Id,
                Name = p.IsDeleted ? L["Pilots:DeletedName", p.DisplayName] : p.DisplayName
            })
            .ToList();

        var sessions = await AsyncExecuter.ToListAsync((await _testSessionRepository.GetQueryableAsync())
            .OrderByDescending(s => s.Date)
            .Select(s => new LookupDto { Id = s.Id, Name = s.Name }));

        return new FlightFilterOptionsDto { Pilots = pilots, TestSessions = sessions };
    }
}
