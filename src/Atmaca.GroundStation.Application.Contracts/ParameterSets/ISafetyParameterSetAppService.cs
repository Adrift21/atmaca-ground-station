using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Atmaca.GroundStation.Pilots;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;

namespace Atmaca.GroundStation.ParameterSets;

public interface ISafetyParameterSetAppService : IApplicationService
{
    /// <summary>The latest version of every set: owner sets first, then by name.</summary>
    Task<ListResultDto<SafetyParameterSetListItemDto>> GetListAsync();

    /// <summary>One version with its values, all versions of the set and the assigned pilots.</summary>
    Task<SafetyParameterSetDto> GetAsync(Guid id);

    /// <summary>Values of the "New set" form (UC-23 step 4).</summary>
    Task<SafetyParameterValuesDto> GetDefaultsAsync(PilotType type);

    /// <summary>The rules violated by the values (UC-23 step 7); empty when the set is valid.</summary>
    Task<List<ParameterViolationDto>> ValidateAsync(ValidateSafetyParameterSetDto input);

    /// <summary>A new set as version 1; also used to store a copy (UC-23 step 3).</summary>
    Task<SafetyParameterSetDto> CreateAsync(CreateSafetyParameterSetDto input);

    /// <summary>Stores edited values as the next version of the set (UC-23 23.2); <paramref name="id"/> must be the latest.</summary>
    Task<SafetyParameterSetDto> CreateVersionAsync(Guid id, SafetyParameterValuesDto values);

    /// <summary>"Suggest k" (UC-23 23.1).</summary>
    Task<ReturnCostSuggestionDto> GetReturnCostSuggestionAsync(GetReturnCostSuggestionInput input);
}
