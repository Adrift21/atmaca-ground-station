using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Atmaca.GroundStation.Fleet;
using Atmaca.GroundStation.ParameterSets;
using Atmaca.GroundStation.Pilots;
using Atmaca.GroundStation.TestSessions;
using Volo.Abp.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Linq;

namespace Atmaca.GroundStation.Flights;

/// <summary>
/// Flight rows with the names of the linked pilot, battery, session and set, newest first.
/// Shared by the Flights page and the dashboard.
/// </summary>
public class FlightListQuery : ITransientDependency
{
    private readonly IRepository<Flight, Guid> _flightRepository;
    private readonly IRepository<Pilot, Guid> _pilotRepository;
    private readonly IRepository<Battery, Guid> _batteryRepository;
    private readonly IRepository<TestSession, Guid> _testSessionRepository;
    private readonly IRepository<SafetyParameterSet, Guid> _parameterSetRepository;
    private readonly IDataFilter _dataFilter;
    private readonly IAsyncQueryableExecuter _asyncExecuter;

    public FlightListQuery(
        IRepository<Flight, Guid> flightRepository,
        IRepository<Pilot, Guid> pilotRepository,
        IRepository<Battery, Guid> batteryRepository,
        IRepository<TestSession, Guid> testSessionRepository,
        IRepository<SafetyParameterSet, Guid> parameterSetRepository,
        IDataFilter dataFilter,
        IAsyncQueryableExecuter asyncExecuter)
    {
        _flightRepository = flightRepository;
        _pilotRepository = pilotRepository;
        _batteryRepository = batteryRepository;
        _testSessionRepository = testSessionRepository;
        _parameterSetRepository = parameterSetRepository;
        _dataFilter = dataFilter;
        _asyncExecuter = asyncExecuter;
    }

    public async Task<(int TotalCount, List<FlightListItemDto> Items)> GetPageAsync(
        GetFlightListInput filter, int skipCount, int maxResultCount)
    {
        // A flight keeps showing its battery and session even after they were soft-deleted.
        using (_dataFilter.Disable<Volo.Abp.ISoftDelete>())
        {
            var flights = (await _flightRepository.GetQueryableAsync())
                .Where(f => filter.PilotId == null || f.PilotId == filter.PilotId)
                .Where(f => filter.TestSessionId == null || f.TestSessionId == filter.TestSessionId)
                .Where(f => filter.Result == null || f.OverallResult == filter.Result)
                .Where(f => filter.From == null || f.StartTime >= filter.From)
                .Where(f => filter.To == null || f.StartTime < filter.To)
                .Where(f => !filter.ExcludeSynthetic || !f.IsSynthetic);

            var query =
                from f in flights
                join p in await _pilotRepository.GetQueryableAsync() on f.PilotId equals (Guid?)p.Id into pj
                from p in pj.DefaultIfEmpty()
                join b in await _batteryRepository.GetQueryableAsync() on f.BatteryId equals (Guid?)b.Id into bj
                from b in bj.DefaultIfEmpty()
                join s in await _testSessionRepository.GetQueryableAsync() on f.TestSessionId equals (Guid?)s.Id into sj
                from s in sj.DefaultIfEmpty()
                join ps in await _parameterSetRepository.GetQueryableAsync() on f.SafetyParameterSetId equals (Guid?)ps.Id into psj
                from ps in psj.DefaultIfEmpty()
                orderby f.StartTime descending
                select new
                {
                    Item = new FlightListItemDto
                    {
                        Id = f.Id,
                        Number = f.Number,
                        StartTime = f.StartTime,
                        PilotName = p == null ? null : p.Name,
                        PilotType = p == null ? null : p.Type,
                        BatteryLabel = b == null ? null : b.Label,
                        Duration = f.Duration,
                        MaxDistance = f.MaxDistance,
                        TestSessionName = s == null ? null : s.Name,
                        ParameterSetName = ps == null ? null : ps.Name,
                        ParameterSetVersion = ps == null ? null : ps.Version,
                        OverallResult = f.OverallResult,
                        IsSynthetic = f.IsSynthetic
                    },
                    PilotNumber = p == null ? (int?)null : p.Number,
                    PilotConsent = p != null && p.DataConsent
                };

            var totalCount = await _asyncExecuter.CountAsync(flights);
            var rows = await _asyncExecuter.ToListAsync(query.Skip(skipCount).Take(maxResultCount));
            foreach (var row in rows.Where(r => r.PilotNumber != null && !r.PilotConsent))
            {
                // Same rule as Pilot.DisplayName: no consent (or erased) → not linked by name (UC-17 17.0.E1).
                row.Item.PilotName = Pilot.FormatAnonymousName(row.PilotNumber!.Value);
            }

            return (totalCount, rows.Select(r => r.Item).ToList());
        }
    }
}
