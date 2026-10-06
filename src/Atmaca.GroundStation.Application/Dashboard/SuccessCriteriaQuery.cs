using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Atmaca.GroundStation.Analysis.Geo;
using Atmaca.GroundStation.Flights;
using Atmaca.GroundStation.SuccessCriteria;
using Atmaca.GroundStation.TestSessions;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Linq;

namespace Atmaca.GroundStation.Dashboard;

/// <summary>
/// Collects the evidence for <see cref="SuccessCriterionEvaluator"/>: analysed flights that are comparable with the
/// criteria (not from a session with wind above the limit, 22.0.E1), the analysis time of the logs and the
/// objectives of completed test sessions.
/// </summary>
public class SuccessCriteriaQuery : ITransientDependency
{
    private readonly IRepository<FlightLog, Guid> _flightLogRepository;
    private readonly IRepository<Flight, Guid> _flightRepository;
    private readonly IRepository<TestSession, Guid> _testSessionRepository;
    private readonly IAsyncQueryableExecuter _asyncExecuter;

    public SuccessCriteriaQuery(
        IRepository<FlightLog, Guid> flightLogRepository,
        IRepository<Flight, Guid> flightRepository,
        IRepository<TestSession, Guid> testSessionRepository,
        IAsyncQueryableExecuter asyncExecuter)
    {
        _flightLogRepository = flightLogRepository;
        _flightRepository = flightRepository;
        _testSessionRepository = testSessionRepository;
        _asyncExecuter = asyncExecuter;
    }

    /// <param name="includeSynthetic">Also count synthetic flights and demo sessions (see SuccessCriterionEvaluator).</param>
    public async Task<IReadOnlyList<CriterionStatus>> EvaluateAsync(bool includeSynthetic = false)
    {
        var logs = await _asyncExecuter.ToListAsync((await _flightLogRepository.GetQueryableAsync())
            .Where(l => l.Status == FlightLogStatus.Analyzed || l.Status == FlightLogStatus.AnalyzedWithWarnings));
        var analysedLogIds = logs.Select(l => l.Id).ToHashSet();

        var sessions = await _testSessionRepository.GetListAsync(includeDetails: true);
        var windySessionIds = sessions.Where(s => s.IsWindAboveLimit).Select(s => s.Id).ToHashSet();

        var flights = (await _asyncExecuter.ToListAsync(await _flightRepository.WithDetailsAsync(f => f.Events, f => f.Metrics)))
            .Where(f => analysedLogIds.Contains(f.FlightLogId))
            .ToList();

        var comparable = flights
            .Where(f => f.TestSessionId == null || !windySessionIds.Contains(f.TestSessionId.Value))
            .Select(ToEvidence)
            .ToList();

        var logEvidence = logs.Select(l => new LogEvidence(
            l.FileName,
            l.UploadedAt,
            flights.Where(f => f.FlightLogId == l.Id).Aggregate(TimeSpan.Zero, (sum, f) => sum + f.Duration),
            l.AnalysisDuration,
            l.IsSynthetic));

        var assessments = sessions
            .Where(s => s.Status == TestSessionStatus.Completed)
            .SelectMany(s => s.Objectives
                .Where(o => o.CriterionId != null)
                .Select(o => new AssessmentEvidence(o.CriterionId!, o.Result, s.Date, s.Id, s.Name, s.IsSynthetic)));

        return SuccessCriterionEvaluator.Evaluate(comparable, logEvidence, assessments, includeSynthetic);
    }

    private static FlightEvidence ToEvidence(Flight flight)
    {
        var metrics = flight.Metrics
            .GroupBy(m => m.Name)
            .ToDictionary(g => g.Key, g => new MetricEvidence(g.First().Value, g.First().Passed));

        // SC-3 counts RTH trials started by the pilot at least 100 m from home, SC-4 link losses at least 50 m away.
        var projection = new LocalProjection(flight.HomePoint.Latitude, flight.HomePoint.Longitude);
        double? DistanceOfFirst(Func<FlightEvent, bool> predicate)
        {
            var first = flight.Events
                .Where(e => predicate(e) && e.Latitude != null && e.Longitude != null)
                .MinBy(e => e.Time);
            return first == null ? null : projection.DistanceTo(first.Latitude!.Value, first.Longitude!.Value);
        }

        return new FlightEvidence(
            flight.Number,
            flight.StartTime,
            flight.Duration,
            metrics,
            DistanceOfFirst(e => e.Type == FlightEventType.RthStart && e.Reason == "PILOT"),
            DistanceOfFirst(e => e.Type == FlightEventType.LinkLost),
            flight.Events.Any(e => e.Type == FlightEventType.FenceRelease),
            flight.Events.Any(e => (e.Type is FlightEventType.ModeChange or FlightEventType.Override) &&
                                   (e.Reason is "NORMAL" or "SPORT")),
            flight.IsSynthetic);
    }
}
