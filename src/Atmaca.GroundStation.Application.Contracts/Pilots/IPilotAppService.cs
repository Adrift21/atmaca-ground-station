using System;
using System.Threading.Tasks;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;

namespace Atmaca.GroundStation.Pilots;

/// <summary>Pilot profiles (UC-17), Administrator only.</summary>
public interface IPilotAppService : IApplicationService
{
    Task<ListResultDto<PilotListItemDto>> GetListAsync(GetPilotListInput input);

    Task<PilotDto> GetAsync(Guid id);

    Task<PilotFormOptionsDto> GetFormOptionsAsync(Guid? pilotId);

    Task<PilotDto> CreateAsync(CreateUpdatePilotDto input);

    Task<PilotDto> UpdateAsync(Guid id, CreateUpdatePilotDto input);

    /// <summary>
    /// Removes the pilot from the lists and assignments (soft delete). The flights keep showing who flew them.
    /// </summary>
    Task DeleteAsync(Guid id);

    /// <summary>
    /// Erases the personal data on request and anonymises the pilot's flights (UC-17 alternative 17.2).
    /// Works for deleted pilots as well.
    /// </summary>
    Task EraseAsync(Guid id);
}
