using System;
using System.Linq;
using System.Threading.Tasks;
using Atmaca.GroundStation.ParameterSets;
using Atmaca.GroundStation.Permissions;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Data;
using Volo.Abp.Domain.Repositories;

namespace Atmaca.GroundStation.Pilots;

[Authorize(GroundStationPermissions.Pilots.Default)]
public class PilotAppService : GroundStationAppService, IPilotAppService
{
    private readonly IRepository<Pilot, Guid> _pilotRepository;
    private readonly IRepository<PilotProfile, Guid> _pilotProfileRepository;
    private readonly IRepository<SafetyParameterSet, Guid> _parameterSetRepository;
    private readonly PilotManager _pilotManager;

    public PilotAppService(
        IRepository<Pilot, Guid> pilotRepository,
        IRepository<PilotProfile, Guid> pilotProfileRepository,
        IRepository<SafetyParameterSet, Guid> parameterSetRepository,
        PilotManager pilotManager)
    {
        _pilotRepository = pilotRepository;
        _pilotProfileRepository = pilotProfileRepository;
        _parameterSetRepository = parameterSetRepository;
        _pilotManager = pilotManager;
    }

    public async Task<ListResultDto<PilotListItemDto>> GetListAsync(GetPilotListInput input)
    {
        using var _ = input.IncludeDeleted ? DataFilter.Disable<ISoftDelete>() : null;

        var query =
            from p in await _pilotRepository.GetQueryableAsync()
            join pp in await _pilotProfileRepository.GetQueryableAsync() on p.PilotProfileId equals (Guid?)pp.Id into ppj
            from pp in ppj.DefaultIfEmpty()
            join s in await _parameterSetRepository.GetQueryableAsync() on p.SafetyParameterSetId equals (Guid?)s.Id into sj
            from s in sj.DefaultIfEmpty()
            orderby p.IsDeleted, p.IsErased, p.Type, p.Name
            select new PilotListItemDto
            {
                Id = p.Id,
                Number = p.Number,
                Name = p.Name,
                Type = p.Type,
                ProfileName = pp == null ? null : pp.Name,
                ParameterSetName = s == null ? null : s.Name,
                ParameterSetVersion = s == null ? null : s.Version,
                ShgmRegistered = p.ShgmRegistered,
                RegistrationDate = p.RegistrationDate,
                DataConsent = p.DataConsent,
                IsErased = p.IsErased,
                IsDeleted = p.IsDeleted
            };

        var items = await AsyncExecuter.ToListAsync(query);
        var loads = await LazyServiceProvider.LazyGetRequiredService<ParameterSetLoadQuery>().GetAsync();
        foreach (var item in items.Where(i => i.ParameterSetName != null))
        {
            item.ParameterSetDrones = loads(item.ParameterSetName!);
        }

        return new ListResultDto<PilotListItemDto>(items);
    }

    public async Task<PilotDto> GetAsync(Guid id)
    {
        return Map(await _pilotRepository.GetAsync(id));
    }

    public async Task<PilotFormOptionsDto> GetFormOptionsAsync(Guid? pilotId)
    {
        var profiles = await _pilotProfileRepository.GetListAsync();
        var versions = await _parameterSetRepository.GetListAsync();
        var currentSetId = pilotId == null ? null : (await _pilotRepository.GetAsync(pilotId.Value)).SafetyParameterSetId;

        var latestIds = versions.GroupBy(v => v.Name).Select(g => g.MaxBy(v => v.Version)!.Id).ToHashSet();

        return new PilotFormOptionsDto
        {
            Profiles = profiles
                .OrderBy(p => p.Type).ThenBy(p => p.Name)
                .Select(p => new PilotProfileLookupDto { Id = p.Id, Name = p.Name, Type = p.Type })
                .ToList(),
            ParameterSets = versions
                .Where(v => latestIds.Contains(v.Id) || v.Id == currentSetId)
                .OrderBy(v => v.Type).ThenBy(v => v.Name, StringComparer.CurrentCulture).ThenByDescending(v => v.Version)
                .Select(v => new ParameterSetLookupDto
                {
                    Id = v.Id,
                    Name = v.Name,
                    Version = v.Version,
                    Type = v.Type,
                    IsLatest = latestIds.Contains(v.Id)
                })
                .ToList()
        };
    }

    [Authorize(GroundStationPermissions.Pilots.Manage)]
    public async Task<PilotDto> CreateAsync(CreateUpdatePilotDto input)
    {
        var pilot = await _pilotManager.CreateAsync(input.Name, input.Type, input.PilotProfileId, input.SafetyParameterSetId);
        pilot.SetShgmRegistration(input.ShgmRegistered, input.RegistrationDate)
            .SetDataConsent(input.DataConsent, input.DataConsentDate);

        await _pilotRepository.InsertAsync(pilot, autoSave: true);
        return Map(pilot);
    }

    [Authorize(GroundStationPermissions.Pilots.Manage)]
    public async Task<PilotDto> UpdateAsync(Guid id, CreateUpdatePilotDto input)
    {
        var pilot = await _pilotRepository.GetAsync(id);

        pilot.SetName(input.Name);
        await _pilotManager.ChangeAsync(pilot, input.Type, input.PilotProfileId, input.SafetyParameterSetId);
        pilot.SetShgmRegistration(input.ShgmRegistered, input.RegistrationDate)
            .SetDataConsent(input.DataConsent, input.DataConsentDate);

        await _pilotRepository.UpdateAsync(pilot, autoSave: true);
        return Map(pilot);
    }

    [Authorize(GroundStationPermissions.Pilots.Manage)]
    public async Task DeleteAsync(Guid id)
    {
        await _pilotRepository.DeleteAsync(id, autoSave: true);
    }

    [Authorize(GroundStationPermissions.Pilots.Manage)]
    public async Task EraseAsync(Guid id)
    {
        // A KVKK request can come after the pilot was deleted.
        using (DataFilter.Disable<ISoftDelete>())
        {
            var pilot = await _pilotRepository.GetAsync(id);
            pilot.Erase();
            await _pilotRepository.UpdateAsync(pilot, autoSave: true);
        }
    }

    private static PilotDto Map(Pilot pilot)
    {
        return new PilotDto
        {
            Id = pilot.Id,
            Number = pilot.Number,
            Name = pilot.Name,
            Type = pilot.Type,
            PilotProfileId = pilot.PilotProfileId,
            SafetyParameterSetId = pilot.SafetyParameterSetId,
            ShgmRegistered = pilot.ShgmRegistered,
            RegistrationDate = pilot.RegistrationDate,
            DataConsent = pilot.DataConsent,
            DataConsentDate = pilot.DataConsentDate,
            IsErased = pilot.IsErased
        };
    }
}
