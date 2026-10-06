using System;
using System.Linq;
using System.Threading.Tasks;
using Atmaca.GroundStation.Flights;
using Atmaca.GroundStation.SuccessCriteria;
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
    private readonly SuccessCriteriaQuery _successCriteriaQuery;

    public DashboardAppService(
        IRepository<FlightLog, Guid> flightLogRepository,
        IRepository<Flight, Guid> flightRepository,
        IRepository<TestSession, Guid> testSessionRepository,
        FlightListQuery flightListQuery,
        SuccessCriteriaQuery successCriteriaQuery)
    {
        _flightLogRepository = flightLogRepository;
        _flightRepository = flightRepository;
        _testSessionRepository = testSessionRepository;
        _flightListQuery = flightListQuery;
        _successCriteriaQuery = successCriteriaQuery;
    }

    public async Task<DashboardDto> GetAsync(bool includeSynthetic = false)
    {
        var now = Clock.Now;
        var allFlights = await _flightRepository.GetQueryableAsync();
        var flights = allFlights.Where(f => includeSynthetic || !f.IsSynthetic);
        var logs = await _flightLogRepository.GetQueryableAsync();
        var sessions = (await _testSessionRepository.GetQueryableAsync()).Where(s => includeSynthetic || !s.IsSynthetic);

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

        var (_, recentFlights) = await _flightListQuery.GetPageAsync(
            new GetFlightListInput { ExcludeSynthetic = !includeSynthetic }, 0, RecentFlightCount);
        var criteria = await _successCriteriaQuery.EvaluateAsync(includeSynthetic);
        var mandatory = criteria.Where(c => c.Criterion.Mandatory).ToList();

        return new DashboardDto
        {
            FlightsAnalysed = durations.Count,
            FlightsLastSevenDays = await AsyncExecuter.CountAsync(analysed.Where(f => f.StartTime >= now.AddDays(-7) && f.StartTime <= now)),
            TotalFlightTime = durations.Aggregate(TimeSpan.Zero, (sum, d) => sum + d),
            CompletedSessionCount = await AsyncExecuter.CountAsync(sessions.Where(s => s.Status == TestSessionStatus.Completed)),
            NextSession = nextSession,
            RecentFlights = recentFlights,
            Criteria = criteria.Select(c => new CriterionStatusDto
            {
                Id = c.Criterion.Id,
                Title = c.Criterion.Title,
                Target = c.Criterion.Target,
                Mandatory = c.Criterion.Mandatory,
                Evaluation = c.Criterion.Evaluation,
                State = c.State,
                Summary = c.Summary,
                EvidenceFlightNumber = c.EvidenceFlightNumber,
                EvidenceSessionId = c.EvidenceSessionId,
                Trials = c.Trials,
                PassedTrials = c.PassedTrials,
                TotalTrials = c.TotalTrials,
                TotalPassed = c.TotalPassed
            }).ToList(),
            MandatoryPassed = mandatory.Count(c => c.State == CriterionState.Pass),
            MandatoryTotal = mandatory.Count,
            MandatoryNotPassed = mandatory.Where(c => c.State != CriterionState.Pass).Select(c => c.Criterion.Id).ToList(),
            IncludesSynthetic = includeSynthetic,
            SyntheticFlightCount = includeSynthetic ? 0 : await AsyncExecuter.CountAsync(allFlights.Where(f => f.IsSynthetic))
        };
    }
}
