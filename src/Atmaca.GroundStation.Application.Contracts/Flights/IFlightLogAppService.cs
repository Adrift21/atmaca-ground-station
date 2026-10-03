using System;
using System.Threading.Tasks;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;
using Volo.Abp.Content;

namespace Atmaca.GroundStation.Flights;

/// <summary>Upload (UC-18) and analysis (UC-19) of flight logs.</summary>
public interface IFlightLogAppService : IApplicationService
{
    Task<FlightLogUploadOptionsDto> GetUploadOptionsAsync();

    /// <summary>
    /// Stores the file unchanged with its SHA-256 and creates the log in status Uploaded. A file that was uploaded
    /// before (same checksum) is rejected.
    /// </summary>
    Task<FlightLogDto> UploadAsync(UploadFlightLogDto input);

    /// <summary>
    /// Decodes and analyses the log (Figure 11): Decoding → Analysing → Analyzed | AnalyzedWithWarnings, or Failed.
    /// Also used for a re-analysis. A failed analysis never changes the existing flights (NFR-R8).
    /// </summary>
    Task<FlightLogDto> AnalyseAsync(Guid id);

    /// <summary>Newest first.</summary>
    Task<PagedResultDto<FlightLogDto>> GetListAsync(PagedResultRequestDto input);

    Task<FlightLogDto> GetAsync(Guid id);

    /// <summary>The original file as uploaded.</summary>
    Task<IRemoteStreamContent> GetOriginalFileAsync(Guid id);

    /// <summary>Deletes the log with its flights and the original file (a wrong upload).</summary>
    Task DeleteAsync(Guid id);
}
