using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Atmaca.GroundStation.Flights.Decoding;
using Volo.Abp;
using Volo.Abp.BlobStoring;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;

namespace Atmaca.GroundStation.Flights;

/// <summary>
/// Accepts uploads (UC-18, Figure 11 "upload accepted [checksum is new]") and gives access to the original files.
/// </summary>
public class FlightLogManager : DomainService
{
    private readonly IRepository<FlightLog, Guid> _flightLogRepository;
    private readonly IBlobContainer<FlightLogContainer> _blobContainer;
    private readonly FlightLogDecoderSelector _decoderSelector;

    public FlightLogManager(
        IRepository<FlightLog, Guid> flightLogRepository,
        IBlobContainer<FlightLogContainer> blobContainer,
        FlightLogDecoderSelector decoderSelector)
    {
        _flightLogRepository = flightLogRepository;
        _blobContainer = blobContainer;
        _decoderSelector = decoderSelector;
    }

    /// <summary>
    /// Stores the file unchanged in BLOB storage and creates the log in status Uploaded. The caller inserts it.
    /// </summary>
    public async Task<FlightLog> CreateAsync(string fileName, Stream content, Guid droneId, CancellationToken cancellationToken = default)
    {
        fileName = Path.GetFileName(Check.NotNullOrWhiteSpace(fileName, nameof(fileName)));
        if (_decoderSelector.Find(fileName) == null)
        {
            throw new BusinessException(GroundStationDomainErrorCodes.FlightLogUnsupportedFileType)
                .WithData("FileName", fileName)
                .WithData("Extensions", string.Join(", ", _decoderSelector.Extensions));
        }

        // A temporary copy gives the size and the SHA-256 before anything is stored.
        var tempPath = Path.GetTempFileName();
        try
        {
            string checksum;
            long size;
            await using (var temp = File.Create(tempPath))
            {
                (checksum, size) = await CopyWithHashAsync(content, temp, FlightLogConsts.MaxFileSize, fileName, cancellationToken);
            }

            if (size == 0)
            {
                throw new BusinessException(GroundStationDomainErrorCodes.FlightLogEmpty).WithData("FileName", fileName);
            }

            var existing = await _flightLogRepository.FindAsync(l => l.Checksum == checksum, includeDetails: true, cancellationToken);
            if (existing != null)
            {
                var flights = existing.Flights.Count == 0
                    ? "no flights"
                    : string.Join(", ", existing.Flights.OrderBy(f => f.Number).Select(f => "#" + f.Number));
                throw new BusinessException(GroundStationDomainErrorCodes.FlightLogDuplicate)
                    .WithData("FileName", fileName)
                    .WithData("ExistingFileName", existing.FileName)
                    .WithData("Flights", flights);
            }

            var id = GuidGenerator.Create();
            var blobName = id.ToString("N") + Path.GetExtension(fileName).ToLowerInvariant();
            await using (var temp = File.OpenRead(tempPath))
            {
                await _blobContainer.SaveAsync(blobName, temp, overrideExisting: false, cancellationToken);
            }

            return new FlightLog(id, fileName, checksum, size, blobName, Clock.Now, droneId);
        }
        finally
        {
            File.Delete(tempPath);
        }
    }

    public Task<bool> HasOriginalAsync(FlightLog log, CancellationToken cancellationToken = default)
    {
        return _blobContainer.ExistsAsync(log.BlobName, cancellationToken);
    }

    /// <summary>The original file, or null if it is not stored (demo data).</summary>
    public Task<Stream?> GetOriginalOrNullAsync(FlightLog log, CancellationToken cancellationToken = default)
    {
        return _blobContainer.GetOrNullAsync(log.BlobName, cancellationToken);
    }

    /// <summary>
    /// Reads the original file and checks it against the checksum taken at upload (NFR-R8). Returns null when the
    /// content changed.
    /// </summary>
    public async Task<MemoryStream?> ReadVerifiedOriginalAsync(FlightLog log, CancellationToken cancellationToken = default)
    {
        await using var blob = await _blobContainer.GetOrNullAsync(log.BlobName, cancellationToken)
                               ?? throw new BusinessException(GroundStationDomainErrorCodes.FlightLogOriginalMissing)
                                   .WithData("FileName", log.FileName);

        var copy = new MemoryStream();
        var (checksum, _) = await CopyWithHashAsync(blob, copy, long.MaxValue, log.FileName, cancellationToken);
        if (checksum != log.Checksum)
        {
            await copy.DisposeAsync();
            return null;
        }

        copy.Position = 0;
        return copy;
    }

    public async Task DeleteOriginalAsync(FlightLog log, CancellationToken cancellationToken = default)
    {
        await _blobContainer.DeleteAsync(log.BlobName, cancellationToken);
    }

    private static async Task<(string Checksum, long Size)> CopyWithHashAsync(Stream source, Stream target, long maxSize,
        string fileName, CancellationToken cancellationToken)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[81920];
        long size = 0;
        int read;
        while ((read = await source.ReadAsync(buffer, cancellationToken)) > 0)
        {
            size += read;
            if (size > maxSize)
            {
                throw new BusinessException(GroundStationDomainErrorCodes.FlightLogTooLarge)
                    .WithData("FileName", fileName)
                    .WithData("MaxMegabytes", maxSize / (1024 * 1024));
            }

            hash.AppendData(buffer, 0, read);
            await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
        }

        return (Convert.ToHexStringLower(hash.GetHashAndReset()), size);
    }
}
