using System;
using System.Linq;
using System.Threading.Tasks;
using Atmaca.GroundStation.Flights;
using Atmaca.GroundStation.Permissions;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Domain.Repositories;

namespace Atmaca.GroundStation.TestSessions;

[Authorize(GroundStationPermissions.TestSessions.Default)]
public class TestSessionAppService : GroundStationAppService, ITestSessionAppService
{
    private readonly IRepository<TestSession, Guid> _testSessionRepository;
    private readonly IRepository<Flight, Guid> _flightRepository;

    public TestSessionAppService(
        IRepository<TestSession, Guid> testSessionRepository,
        IRepository<Flight, Guid> flightRepository)
    {
        _testSessionRepository = testSessionRepository;
        _flightRepository = flightRepository;
    }

    public async Task<ListResultDto<TestSessionListItemDto>> GetListAsync()
    {
        var flights = await _flightRepository.GetQueryableAsync();
        var query =
            from s in await _testSessionRepository.GetQueryableAsync()
            orderby s.Date descending
            select new TestSessionListItemDto
            {
                Id = s.Id,
                Name = s.Name,
                Date = s.Date,
                Field = s.Field,
                Objectives = s.Objectives,
                Status = s.Status,
                FlightCount = flights.Count(f => f.TestSessionId == s.Id)
            };

        return new ListResultDto<TestSessionListItemDto>(await AsyncExecuter.ToListAsync(query));
    }
}
