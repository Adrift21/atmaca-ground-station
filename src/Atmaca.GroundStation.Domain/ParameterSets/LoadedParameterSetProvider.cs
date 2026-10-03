using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;

namespace Atmaca.GroundStation.ParameterSets;

/// <summary>The version of a set last loaded on a drone, i.e. of its last configuration script for that drone.</summary>
/// <param name="RecordedAt">When the script was stored (orders the loads, see <see cref="LoadedParameterSetProvider.GetLastLoadedAsync"/>).</param>
public sealed record LoadedSetVersion(Guid DroneId, Guid SetId, string SetName, int Version, DateTime GeneratedAt,
    DateTime RecordedAt);

/// <summary>
/// Which safety parameter set a drone carries: the version of the last configuration script generated for it (team
/// decision on RAD P3). Flights are analysed with the version that was loaded at the time of the flight unless the
/// uploader chose a set, and the ground station warns while the latest version of a set has not been loaded yet.
/// </summary>
public class LoadedParameterSetProvider : DomainService
{
    private readonly IRepository<ConfigurationScript, Guid> _scriptRepository;
    private readonly IRepository<SafetyParameterSet, Guid> _setRepository;

    public LoadedParameterSetProvider(
        IRepository<ConfigurationScript, Guid> scriptRepository,
        IRepository<SafetyParameterSet, Guid> setRepository)
    {
        _scriptRepository = scriptRepository;
        _setRepository = setRepository;
    }

    /// <summary>The set version of the last script generated for the drone up to <paramref name="time"/>; null if none.</summary>
    public async Task<Guid?> FindLoadedAtAsync(Guid droneId, DateTime time)
    {
        return await AsyncExecuter.FirstOrDefaultAsync((await _scriptRepository.GetQueryableAsync())
            .Where(s => s.DroneId == droneId && s.GeneratedAt <= time)
            .OrderByDescending(s => s.GeneratedAt)
            .Select(s => (Guid?)s.SafetyParameterSetId));
    }

    /// <summary>
    /// For every drone and set name, the version loaded last: the set's script that was recorded last for the drone.
    /// </summary>
    /// <remarks>
    /// "Recorded last" rather than "generated last": the demo scripts carry the generation times of the mock-ups
    /// (November 2026) but are stored when the database is seeded, so a script generated today must still count as the
    /// newer one. In real use both orders are the same.
    /// </remarks>
    public async Task<IReadOnlyList<LoadedSetVersion>> GetLastLoadedAsync()
    {
        var scripts = await AsyncExecuter.ToListAsync((await _scriptRepository.GetQueryableAsync())
            .Select(s => new { s.SafetyParameterSetId, s.DroneId, s.GeneratedAt, s.CreationTime }));
        if (scripts.Count == 0)
        {
            return [];
        }

        var sets = (await _setRepository.GetListAsync()).ToDictionary(s => s.Id);
        return scripts
            .Where(s => sets.ContainsKey(s.SafetyParameterSetId))
            .Select(s => (Script: s, Set: sets[s.SafetyParameterSetId]))
            .GroupBy(x => (x.Script.DroneId, x.Set.Name))
            .Select(g => g.OrderBy(x => x.Script.CreationTime).ThenBy(x => x.Script.GeneratedAt).Last())
            .Select(x => new LoadedSetVersion(x.Script.DroneId, x.Set.Id, x.Set.Name, x.Set.Version, x.Script.GeneratedAt,
                x.Script.CreationTime))
            .ToList();
    }
}
