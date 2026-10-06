using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Atmaca.GroundStation.Flights;
using Atmaca.GroundStation.Permissions;
using Atmaca.GroundStation.Pilots;
using Atmaca.GroundStation.SuccessCriteria;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Data;
using Volo.Abp.Domain.Repositories;

namespace Atmaca.GroundStation.TestSessions;

[Authorize(GroundStationPermissions.TestSessions.Default)]
public class TestSessionAppService : GroundStationAppService, ITestSessionAppService
{
    private readonly IRepository<TestSession, Guid> _testSessionRepository;
    private readonly IRepository<Flight, Guid> _flightRepository;
    private readonly IRepository<Pilot, Guid> _pilotRepository;

    public TestSessionAppService(
        IRepository<TestSession, Guid> testSessionRepository,
        IRepository<Flight, Guid> flightRepository,
        IRepository<Pilot, Guid> pilotRepository)
    {
        _testSessionRepository = testSessionRepository;
        _flightRepository = flightRepository;
        _pilotRepository = pilotRepository;
    }

    public async Task<ListResultDto<TestSessionListItemDto>> GetListAsync()
    {
        var sessions = (await _testSessionRepository.WithDetailsAsync(s => s.Objectives)).OrderByDescending(s => s.Date);
        var flightCounts = await AsyncExecuter.ToListAsync((await _flightRepository.GetQueryableAsync())
            .Where(f => f.TestSessionId != null)
            .GroupBy(f => f.TestSessionId)
            .Select(g => new { SessionId = g.Key!.Value, Count = g.Count() }));

        var items = (await AsyncExecuter.ToListAsync(sessions)).Select(s => new TestSessionListItemDto
        {
            Id = s.Id,
            Name = s.Name,
            Date = s.Date,
            Field = s.Field,
            CriterionIds = s.Objectives.OrderBy(o => o.Position).Select(o => o.CriterionId).OfType<string>().Distinct().ToList(),
            FreeTaskCount = s.Objectives.Count(o => o.CriterionId == null),
            WindAboveLimit = s.IsWindAboveLimit,
            IsSynthetic = s.IsSynthetic,
            Status = s.Status,
            FlightCount = flightCounts.FirstOrDefault(c => c.SessionId == s.Id)?.Count ?? 0
        }).ToList();

        return new ListResultDto<TestSessionListItemDto>(items);
    }

    public async Task<TestSessionDto> GetAsync(Guid id)
    {
        var session = await _testSessionRepository.GetAsync(id);
        return await MapAsync(session);
    }

    public Task<TestSessionFormOptionsDto> GetFormOptionsAsync()
    {
        return Task.FromResult(new TestSessionFormOptionsDto
        {
            Criteria = SuccessCriteriaCatalog.All
                .Select(c => new CriterionOptionDto { Id = c.Id, Title = c.Title, Target = c.Target })
                .ToList(),
            WindLimit = TestSessionConsts.WindLimit
        });
    }

    [Authorize(GroundStationPermissions.TestSessions.Manage)]
    public async Task<TestSessionDto> CreateAsync(CreateUpdateTestSessionDto input)
    {
        var session = new TestSession(GuidGenerator.Create(), input.Name, input.Date, input.Field);
        Apply(session, input);
        await _testSessionRepository.InsertAsync(session, autoSave: true);
        return await MapAsync(session);
    }

    [Authorize(GroundStationPermissions.TestSessions.Manage)]
    public async Task<TestSessionDto> UpdateAsync(Guid id, CreateUpdateTestSessionDto input)
    {
        var session = await _testSessionRepository.GetAsync(id);
        session.SetName(input.Name).SetField(input.Field);
        Apply(session, input);
        await _testSessionRepository.UpdateAsync(session, autoSave: true);
        return await MapAsync(session);
    }

    [Authorize(GroundStationPermissions.TestSessions.Manage)]
    public async Task<TestSessionDto> MarkObjectiveAsync(Guid id, Guid objectiveId, MarkTestObjectiveDto input)
    {
        var session = await _testSessionRepository.GetAsync(id);
        var flightIds = await GetFlightIdsAsync(id);
        session.MarkObjective(objectiveId, input.Result, input.EvidenceFlightId, flightIds);
        await _testSessionRepository.UpdateAsync(session, autoSave: true);
        return await MapAsync(session);
    }

    [Authorize(GroundStationPermissions.TestSessions.Manage)]
    public async Task<TestSessionDto> CompleteAsync(Guid id)
    {
        var session = await _testSessionRepository.GetAsync(id);
        session.Complete();
        await _testSessionRepository.UpdateAsync(session, autoSave: true);
        return await MapAsync(session);
    }

    [Authorize(GroundStationPermissions.TestSessions.Manage)]
    public async Task<TestSessionDto> CancelAsync(Guid id, CancelTestSessionDto input)
    {
        var session = await _testSessionRepository.GetAsync(id);
        session.Cancel(input.Reason);
        await _testSessionRepository.UpdateAsync(session, autoSave: true);
        return await MapAsync(session);
    }

    public async Task<List<LinkableFlightDto>> GetLinkableFlightsAsync(Guid id)
    {
        using (DataFilter.Disable<ISoftDelete>())
        {
            var query =
                from f in await _flightRepository.GetQueryableAsync()
                join s in await _testSessionRepository.GetQueryableAsync() on f.TestSessionId equals (Guid?)s.Id into sj
                from s in sj.DefaultIfEmpty()
                join p in await _pilotRepository.GetQueryableAsync() on f.PilotId equals (Guid?)p.Id into pj
                from p in pj.DefaultIfEmpty()
                where f.TestSessionId != id
                orderby f.StartTime descending
                select new { Flight = f, SessionName = s == null ? null : s.Name, Pilot = p };

            return (await AsyncExecuter.ToListAsync(query)).Select(r => new LinkableFlightDto
            {
                Id = r.Flight.Id,
                Number = r.Flight.Number,
                StartTime = r.Flight.StartTime,
                Duration = r.Flight.Duration,
                PilotName = r.Pilot?.DisplayName,
                CurrentSessionName = r.SessionName
            }).ToList();
        }
    }

    [Authorize(GroundStationPermissions.TestSessions.Manage)]
    public async Task<TestSessionDto> LinkFlightAsync(Guid id, Guid flightId)
    {
        var session = await _testSessionRepository.GetAsync(id);
        if (session.Status == TestSessionStatus.Cancelled)
        {
            throw new BusinessException(GroundStationDomainErrorCodes.TestSessionCancelled).WithData("Name", session.Name);
        }

        var flight = await _flightRepository.GetAsync(flightId, includeDetails: false);
        if (flight.TestSessionId is { } previousId && previousId != id)
        {
            // A flight belongs to one session: it stops being the evidence of the previous one.
            var previous = await _testSessionRepository.GetAsync(previousId);
            previous.ForgetFlight(flightId);
            await _testSessionRepository.UpdateAsync(previous);
        }

        flight.LinkTestSession(session.Id);
        await _flightRepository.UpdateAsync(flight, autoSave: true);
        return await MapAsync(session);
    }

    [Authorize(GroundStationPermissions.TestSessions.Manage)]
    public async Task<TestSessionDto> UnlinkFlightAsync(Guid id, Guid flightId)
    {
        var session = await _testSessionRepository.GetAsync(id);
        var flight = await _flightRepository.GetAsync(flightId, includeDetails: false);
        if (flight.TestSessionId == id)
        {
            flight.LinkTestSession(null);
            session.ForgetFlight(flightId);
            await _flightRepository.UpdateAsync(flight);
            await _testSessionRepository.UpdateAsync(session, autoSave: true);
        }

        return await MapAsync(session);
    }

    private void Apply(TestSession session, CreateUpdateTestSessionDto input)
    {
        session.SetTimes(input.Date, input.EndTime)
            .SetPeople(input.Observer, input.Recorder)
            .SetConditions(input.WindSpeed, input.WindGust, input.Temperature)
            .SetChecklist(input.ChecklistPassed, input.ChecklistTotal)
            .SetNotes(input.Notes)
            .SetObjectives(input.Objectives.Select(o => (o.Id ?? GuidGenerator.Create(), o.CriterionId, o.Description)));
    }

    private async Task<List<Guid>> GetFlightIdsAsync(Guid sessionId) =>
        await AsyncExecuter.ToListAsync((await _flightRepository.GetQueryableAsync())
            .Where(f => f.TestSessionId == sessionId)
            .Select(f => f.Id));

    private async Task<TestSessionDto> MapAsync(TestSession session)
    {
        List<SessionFlightDto> flights;
        using (DataFilter.Disable<ISoftDelete>())
        {
            var query =
                from f in await _flightRepository.GetQueryableAsync()
                join p in await _pilotRepository.GetQueryableAsync() on f.PilotId equals (Guid?)p.Id into pj
                from p in pj.DefaultIfEmpty()
                where f.TestSessionId == session.Id
                orderby f.StartTime
                select new { Flight = f, Pilot = p };
            flights = (await AsyncExecuter.ToListAsync(query)).Select(r => new SessionFlightDto
            {
                Id = r.Flight.Id,
                Number = r.Flight.Number,
                StartTime = r.Flight.StartTime,
                Duration = r.Flight.Duration,
                // Same rule as everywhere: the name only with the pilot's consent (UC-17).
                PilotName = r.Pilot?.DisplayName,
                PilotType = r.Pilot?.Type,
                Notes = r.Flight.Notes,
                OverallResult = r.Flight.OverallResult
            }).ToList();
        }

        return new TestSessionDto
        {
            Id = session.Id,
            Name = session.Name,
            Date = session.Date,
            EndTime = session.EndTime,
            Field = session.Field,
            WindSpeed = session.WindSpeed,
            WindGust = session.WindGust,
            Temperature = session.Temperature,
            WindAboveLimit = session.IsWindAboveLimit,
            IsSynthetic = session.IsSynthetic,
            WindLimit = TestSessionConsts.WindLimit,
            Observer = session.Observer,
            Recorder = session.Recorder,
            Pilots = flights.Where(f => f.PilotName != null).Select(f => f.PilotName!).Distinct().ToList(),
            ChecklistPassed = session.ChecklistPassed,
            ChecklistTotal = session.ChecklistTotal,
            Status = session.Status,
            CancelReason = session.CancelReason,
            Notes = session.Notes,
            Objectives = session.Objectives.OrderBy(o => o.Position).Select(o => new TestObjectiveDto
            {
                Id = o.Id,
                CriterionId = o.CriterionId,
                CriterionTitle = SuccessCriteriaCatalog.Find(o.CriterionId)?.Title,
                Description = o.Description,
                Result = o.Result,
                EvidenceFlightId = o.EvidenceFlightId,
                EvidenceFlightNumber = flights.FirstOrDefault(f => f.Id == o.EvidenceFlightId)?.Number
            }).ToList(),
            Flights = flights
        };
    }
}
