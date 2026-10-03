using System;
using System.Linq;
using System.Threading.Tasks;
using Atmaca.GroundStation.Flights;
using Atmaca.GroundStation.TestSessions;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp.Domain.Repositories;

namespace Atmaca.GroundStation.Dashboard;

[Authorize]
public class DashboardAppService : GroundStationAppService, IDashboardAppService
{
    private const int RecentFlightCount = 4;

    private readonly IRepository<FlightLog, Guid> _flightLogRepository;
    private readonly IRepository<Flight, Guid> _flightRepository;
    private readonly IRepository<TestSession, Guid> _testSessionRepository;
    private readonly FlightListQuery _flightListQuery;

    public DashboardAppService(
        IRepository<FlightLog, Guid> flightLogRepository,
        IRepository<Flight, Guid> flightRepository,
        IRepository<TestSession, Guid> testSessionRepository,
        FlightListQuery flightListQuery)
    {
        _flightLogRepository = flightLogRepository;
        _flightRepository = flightRepository;
        _testSessionRepository = testSessionRepository;
        _flightListQuery = flightListQuery;
    }

    public async Task<DashboardDto> GetAsync()
    {
        var now = Clock.Now;
        var flights = await _flightRepository.GetQueryableAsync();
        var logs = await _flightLogRepository.GetQueryableAsync();
        var sessions = await _testSessionRepository.GetQueryableAsync();

        var analysed =
            from f in flights
            join l in logs on f.FlightLogId equals l.Id
            where l.Status == FlightLogStatus.Analyzed || l.Status == FlightLogStatus.AnalyzedWithWarnings
            select f;

        // Summed in memory: TimeSpan sums are not translated by every provider.
        var durations = await AsyncExecuter.ToListAsync(analysed.Select(f => f.Duration));

        var nextSession = await AsyncExecuter.FirstOrDefaultAsync(sessions
            .Where(s => s.Status == TestSessionStatus.Planned && s.Date >= now.Date)
            .OrderBy(s => s.Date)
            .Select(s => new NextSessionDto { Id = s.Id, Name = s.Name, Date = s.Date, Field = s.Field }));

        var (_, recentFlights) = await _flightListQuery.GetPageAsync(new GetFlightListInput(), 0, RecentFlightCount);

        return new DashboardDto
        {
            FlightsAnalysed = durations.Count,
            FlightsLastSevenDays = await AsyncExecuter.CountAsync(analysed.Where(f => f.StartTime >= now.AddDays(-7) && f.StartTime <= now)),
            TotalFlightTime = durations.Aggregate(TimeSpan.Zero, (sum, d) => sum + d),
            CompletedSessionCount = await AsyncExecuter.CountAsync(sessions.Where(s => s.Status == TestSessionStatus.Completed)),
            NextSession = nextSession,
            RecentFlights = recentFlights
        };
    }
}
