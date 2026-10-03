using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Atmaca.GroundStation.Fleet;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;

namespace Atmaca.GroundStation.ParameterSets;

/// <summary>
/// Which version of each set the drones carry, for the warning "the latest version has not been loaded on the drone
/// yet" on the set and pilot pages (RAD P3).
/// </summary>
public class ParameterSetLoadQuery : ITransientDependency
{
    private readonly LoadedParameterSetProvider _loadedSets;
    private readonly IRepository<Drone, Guid> _droneRepository;

    public ParameterSetLoadQuery(LoadedParameterSetProvider loadedSets, IRepository<Drone, Guid> droneRepository)
    {
        _loadedSets = loadedSets;
        _droneRepository = droneRepository;
    }

    /// <returns>A lookup from a set name to the version each drone carries.</returns>
    public async Task<Func<string, List<ParameterSetLoadDto>>> GetAsync()
    {
        var drones = (await _droneRepository.GetListAsync()).OrderBy(d => d.Name).ToList();
        var loaded = await _loadedSets.GetLastLoadedAsync();

        return setName => drones
            .Select(drone =>
            {
                var load = loaded.FirstOrDefault(l => l.DroneId == drone.Id && l.SetName == setName);
                return new ParameterSetLoadDto
                {
                    DroneId = drone.Id,
                    DroneName = drone.Name,
                    LoadedVersion = load?.Version,
                    LoadedAt = load?.GeneratedAt
                };
            })
            .ToList();
    }
}
