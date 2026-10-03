using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;

namespace Atmaca.GroundStation.TestSessions;

/// <summary>UC-22 Manage Test Sessions.</summary>
public interface ITestSessionAppService : IApplicationService
{
    /// <summary>All sessions, newest first.</summary>
    Task<ListResultDto<TestSessionListItemDto>> GetListAsync();

    Task<TestSessionDto> GetAsync(Guid id);

    Task<TestSessionFormOptionsDto> GetFormOptionsAsync();

    /// <summary>A new session with the status Planned (UC-22 steps 3–6).</summary>
    Task<TestSessionDto> CreateAsync(CreateUpdateTestSessionDto input);

    /// <summary>Weather, people, checklist, objectives and notes (step 7).</summary>
    Task<TestSessionDto> UpdateAsync(Guid id, CreateUpdateTestSessionDto input);

    /// <summary>Marks one objective as passed, failed or open again (step 8).</summary>
    Task<TestSessionDto> MarkObjectiveAsync(Guid id, Guid objectiveId, MarkTestObjectiveDto input);

    /// <summary>Planned → Completed; every objective must be marked (step 8).</summary>
    Task<TestSessionDto> CompleteAsync(Guid id);

    /// <summary>Planned → Cancelled with a reason (22.1).</summary>
    Task<TestSessionDto> CancelAsync(Guid id, CancelTestSessionDto input);

    /// <summary>Flights that are not linked to this session, newest first.</summary>
    Task<List<LinkableFlightDto>> GetLinkableFlightsAsync(Guid id);

    /// <summary>Links an uploaded flight to the session (step 7); a flight belongs to at most one session.</summary>
    Task<TestSessionDto> LinkFlightAsync(Guid id, Guid flightId);

    Task<TestSessionDto> UnlinkFlightAsync(Guid id, Guid flightId);
}
