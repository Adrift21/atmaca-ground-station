using System;
using System.Linq;
using System.Threading.Tasks;
using Atmaca.GroundStation.Permissions;
using Atmaca.GroundStation.Pilots;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Domain.Repositories;

namespace Atmaca.GroundStation.ParameterSets;

[Authorize(GroundStationPermissions.ParameterSets.Default)]
public class SafetyParameterSetAppService : GroundStationAppService, ISafetyParameterSetAppService
{
    private readonly IRepository<SafetyParameterSet, Guid> _parameterSetRepository;
    private readonly IRepository<Pilot, Guid> _pilotRepository;

    public SafetyParameterSetAppService(
        IRepository<SafetyParameterSet, Guid> parameterSetRepository,
        IRepository<Pilot, Guid> pilotRepository)
    {
        _parameterSetRepository = parameterSetRepository;
        _pilotRepository = pilotRepository;
    }

    public async Task<ListResultDto<SafetyParameterSetListItemDto>> GetListAsync()
    {
        // A handful of sets with a few versions each: grouping in memory is simpler than SQL window functions.
        var versions = await _parameterSetRepository.GetListAsync();
        var pilots = await _pilotRepository.GetListAsync(p => p.SafetyParameterSetId != null);

        var items = versions
            .GroupBy(v => v.Name)
            .Select(group =>
            {
                var latest = group.MaxBy(v => v.Version)!;
                var versionIds = group.Select(v => v.Id).ToHashSet();
                return new SafetyParameterSetListItemDto
                {
                    Id = latest.Id,
                    Name = latest.Name,
                    Type = latest.Type,
                    Version = latest.Version,
                    AssignedPilots = pilots
                        .Where(p => versionIds.Contains(p.SafetyParameterSetId!.Value))
                        .OrderBy(p => p.IsErased).ThenBy(p => p.Type).ThenBy(p => p.DisplayName)
                        .Select(p => p.DisplayName)
                        .ToList(),
                    RadiusR = latest.FenceRule.RadiusR,
                    AltitudeH = latest.FenceRule.AltitudeH,
                    RthAltitude = latest.ReturnSettings.RthAltitude,
                    UpdatedAt = latest.CreationTime
                };
            })
            .OrderBy(s => s.Type).ThenBy(s => s.Name, StringComparer.CurrentCulture)
            .ToList();

        return new ListResultDto<SafetyParameterSetListItemDto>(items);
    }
}
