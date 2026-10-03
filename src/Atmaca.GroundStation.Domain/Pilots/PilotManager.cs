using System;
using System.Linq;
using System.Threading.Tasks;
using Atmaca.GroundStation.ParameterSets;
using Volo.Abp;
using Volo.Abp.Data;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;

namespace Atmaca.GroundStation.Pilots;

/// <summary>
/// Creates pilots (next <see cref="Pilot.Number"/>) and changes their type, transmitter profile and
/// parameter set together, so that a guest always flies with guest settings (UC-17 step 6, NFR-R5).
/// </summary>
public class PilotManager : DomainService
{
    private readonly IRepository<Pilot, Guid> _pilotRepository;
    private readonly IRepository<PilotProfile, Guid> _pilotProfileRepository;
    private readonly IRepository<SafetyParameterSet, Guid> _parameterSetRepository;
    private readonly IDataFilter _dataFilter;

    public PilotManager(
        IRepository<Pilot, Guid> pilotRepository,
        IRepository<PilotProfile, Guid> pilotProfileRepository,
        IRepository<SafetyParameterSet, Guid> parameterSetRepository,
        IDataFilter dataFilter)
    {
        _pilotRepository = pilotRepository;
        _pilotProfileRepository = pilotProfileRepository;
        _parameterSetRepository = parameterSetRepository;
        _dataFilter = dataFilter;
    }

    public async Task<Pilot> CreateAsync(string name, PilotType type, Guid? pilotProfileId, Guid? safetyParameterSetId)
    {
        // Deleted pilots count as well: a number is never given twice ("Pilot #n" must stay unambiguous).
        int lastNumber;
        using (_dataFilter.Disable<ISoftDelete>())
        {
            lastNumber = await AsyncExecuter.MaxAsync(
                (await _pilotRepository.GetQueryableAsync()).Select(p => (int?)p.Number)) ?? 0;
        }

        var pilot = new Pilot(GuidGenerator.Create(), lastNumber + 1, name, type);
        await ChangeAsync(pilot, type, pilotProfileId, safetyParameterSetId);
        return pilot;
    }

    public async Task ChangeAsync(Pilot pilot, PilotType type, Guid? pilotProfileId, Guid? safetyParameterSetId)
    {
        if (type == PilotType.Guest)
        {
            var profile = pilotProfileId == null ? null : await _pilotProfileRepository.GetAsync(pilotProfileId.Value);
            if (profile != null && profile.Type != PilotType.Guest)
            {
                throw new BusinessException(GroundStationDomainErrorCodes.PilotGuestNeedsGuestProfile)
                    .WithData("ProfileName", profile.Name);
            }

            var set = safetyParameterSetId == null ? null : await _parameterSetRepository.GetAsync(safetyParameterSetId.Value);
            if (set == null || set.Type != PilotType.Guest)
            {
                throw new BusinessException(GroundStationDomainErrorCodes.PilotGuestNeedsGuestSet)
                    .WithData("SetName", set == null ? "none" : $"{set.Name} v{set.Version}");
            }
        }

        pilot.SetType(type)
            .AssignProfile(pilotProfileId)
            .AssignParameterSet(safetyParameterSetId);
    }
}
