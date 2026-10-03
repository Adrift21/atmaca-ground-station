using System;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;
using Volo.Abp.Content;

namespace Atmaca.GroundStation.ParameterSets;

/// <summary>UC-24: INAV configuration scripts of a parameter-set version.</summary>
public interface IConfigurationScriptAppService : IApplicationService
{
    Task<ScriptOptionsDto> GetOptionsAsync(Guid setId);

    /// <summary>Validates the set again, generates the script and records it (UC-24 steps 4–7).</summary>
    Task<ConfigurationScriptDto> GenerateAsync(Guid setId, GenerateConfigurationScriptDto input);

    Task<ConfigurationScriptDto> GetAsync(Guid id);

    /// <summary>Lines changed since the previous script of the set for the same drone; null if there is none (24.1).</summary>
    Task<ScriptDiffDto?> GetDiffAsync(Guid id);

    /// <summary>The script as a .txt download (UC-24 step 6).</summary>
    Task<IRemoteStreamContent> GetFileAsync(Guid id);
}
