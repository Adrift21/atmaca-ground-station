using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Atmaca.GroundStation.Pilots;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;

namespace Atmaca.GroundStation.ParameterSets;

/// <summary>
/// Creates sets and their versions (UC-23). Every save is validated; an edit never changes a stored version but
/// adds the next one, and only the latest version can be edited (POST-1).
/// </summary>
public class SafetyParameterSetManager : DomainService
{
    private readonly IRepository<SafetyParameterSet, Guid> _parameterSetRepository;
    private readonly IRepository<Pilot, Guid> _pilotRepository;

    public SafetyParameterSetManager(
        IRepository<SafetyParameterSet, Guid> parameterSetRepository,
        IRepository<Pilot, Guid> pilotRepository)
    {
        _parameterSetRepository = parameterSetRepository;
        _pilotRepository = pilotRepository;
    }

    /// <summary>A new set as version 1 (UC-23 23.0, also after "copy": the copy is only stored when saved).</summary>
    public async Task<SafetyParameterSet> CreateAsync(string name, PilotType type, FenceRule fence,
        BatteryRthRule battery, ReturnSettings settings)
    {
        name = Check.NotNullOrWhiteSpace(name, nameof(name), SafetyParameterSetConsts.MaxNameLength).Trim();
        if (await _parameterSetRepository.AnyAsync(s => s.Name == name))
        {
            throw new BusinessException(GroundStationDomainErrorCodes.ParameterSetNameExists).WithData("Name", name);
        }

        EnsureValid(type, fence, battery, settings);
        return new SafetyParameterSet(GuidGenerator.Create(), name, type, fence, battery, settings);
    }

    /// <summary>
    /// UC-23 23.2: stores the edited values as the next version. Pilots assigned to an earlier version of the set
    /// move to the new one, because a pilot is assigned to the set, not to one of its versions.
    /// </summary>
    public async Task<SafetyParameterSet> CreateNextVersionAsync(SafetyParameterSet current, FenceRule fence,
        BatteryRthRule battery, ReturnSettings settings)
    {
        var latest = await GetLatestVersionAsync(current.Name);
        if (latest.Id != current.Id)
        {
            throw new BusinessException(GroundStationDomainErrorCodes.ParameterSetNotLatest)
                .WithData("Name", current.Name)
                .WithData("Version", current.Version)
                .WithData("Latest", latest.Version);
        }

        EnsureValid(current.Type, fence, battery, settings);
        var next = current.CreateNextVersion(GuidGenerator.Create(), fence, battery, settings);

        var versionIds = (await _parameterSetRepository.GetListAsync(s => s.Name == current.Name)).Select(s => s.Id).ToList();
        var pilots = await _pilotRepository.GetListAsync(p => p.SafetyParameterSetId != null
                                                              && versionIds.Contains(p.SafetyParameterSetId.Value)
                                                              && !p.IsErased);
        foreach (var pilot in pilots)
        {
            pilot.AssignParameterSet(next.Id);
        }

        await _pilotRepository.UpdateManyAsync(pilots);
        return next;
    }

    public async Task<SafetyParameterSet> GetLatestVersionAsync(string name)
    {
        return (await _parameterSetRepository.GetListAsync(s => s.Name == name)).MaxBy(s => s.Version)
               ?? throw new Volo.Abp.Domain.Entities.EntityNotFoundException(typeof(SafetyParameterSet), name);
    }

    /// <summary>UC-23 exception 23.0.E1; the second check before a script is generated (RAD Figure 7).</summary>
    public static void EnsureValid(PilotType type, FenceRule fence, BatteryRthRule battery, ReturnSettings settings)
    {
        var violations = SafetyParameterSetValidator.Validate(type, fence, battery, settings);
        if (violations.Count > 0)
        {
            throw new SafetyParameterSetInvalidException(violations);
        }
    }
}

/// <summary>The set breaks one or more rules; <see cref="Violations"/> name the fields for the editor.</summary>
public class SafetyParameterSetInvalidException : BusinessException
{
    public IReadOnlyList<ParameterViolation> Violations { get; }

    public SafetyParameterSetInvalidException(IReadOnlyList<ParameterViolation> violations)
        : base(GroundStationDomainErrorCodes.ParameterSetInvalid)
    {
        Violations = violations;
        WithData("Count", violations.Count);
        WithData("Violations", string.Join(" ", violations.Select(v => v.Message)));
    }
}
