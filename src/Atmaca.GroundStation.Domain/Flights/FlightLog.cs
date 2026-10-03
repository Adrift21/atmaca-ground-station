using System;
using System.Collections.Generic;
using System.Linq;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace Atmaca.GroundStation.Flights;

/// <summary>
/// An uploaded blackbox file (aggregate root). Keeps the original file reference, its checksum and the
/// processing status; contains one flight per arming period. The uploader is <c>CreatorId</c>.
/// </summary>
public class FlightLog : AuditedAggregateRoot<Guid>
{
    public string FileName { get; private set; }

    public DateTime UploadedAt { get; private set; }

    /// <summary>SHA-256 of the original file, lower-case hex (NFR-R8). Unique: used for duplicate detection.</summary>
    public string Checksum { get; private set; }

    /// <summary>Size of the original file in bytes.</summary>
    public long FileSize { get; private set; }

    /// <summary>Name of the original file in BLOB storage.</summary>
    public string BlobName { get; private set; }

    public FlightLogStatus Status { get; private set; }

    /// <summary>Reason for <see cref="FlightLogStatus.Failed"/> or <see cref="FlightLogStatus.AnalyzedWithWarnings"/>.</summary>
    public string? StatusMessage { get; private set; }

    /// <summary>Firmware version read from the log header.</summary>
    public string? FirmwareVersion { get; private set; }

    public double? FramesLostPercent { get; private set; }

    public ICollection<Flight> Flights { get; private set; }

    protected FlightLog()
    {
        FileName = null!;
        Checksum = null!;
        BlobName = null!;
        Flights = new List<Flight>();
    }

    public FlightLog(Guid id, string fileName, string checksum, long fileSize, string blobName, DateTime uploadedAt)
        : base(id)
    {
        FileName = Check.NotNullOrWhiteSpace(fileName, nameof(fileName), FlightLogConsts.MaxFileNameLength);
        Checksum = Check.NotNullOrWhiteSpace(checksum, nameof(checksum),
            FlightLogConsts.ChecksumLength, FlightLogConsts.ChecksumLength);
        FileSize = fileSize >= 0 ? fileSize : throw new ArgumentOutOfRangeException(nameof(fileSize));
        BlobName = Check.NotNullOrWhiteSpace(blobName, nameof(blobName), FlightLogConsts.MaxBlobNameLength);
        UploadedAt = uploadedAt;
        Status = FlightLogStatus.Uploaded;
        Flights = new List<Flight>();
    }

    /* State machine of RAD Figure 11 */

    /// <summary>analyse() from Uploaded, reanalyse() from Failed, Analyzed or AnalyzedWithWarnings.</summary>
    public void StartDecoding()
    {
        EnsureStatus(FlightLogStatus.Decoding,
            FlightLogStatus.Uploaded, FlightLogStatus.Failed,
            FlightLogStatus.Analyzed, FlightLogStatus.AnalyzedWithWarnings);

        Status = FlightLogStatus.Decoding;
        StatusMessage = null;
    }

    /// <summary>The decoder returned data.</summary>
    public void StartAnalysing(string? firmwareVersion, double? framesLostPercent)
    {
        EnsureStatus(FlightLogStatus.Analysing, FlightLogStatus.Decoding);

        FirmwareVersion = Check.Length(firmwareVersion, nameof(firmwareVersion), FlightLogConsts.MaxFirmwareVersionLength);
        FramesLostPercent = framesLostPercent;
        Status = FlightLogStatus.Analysing;
    }

    /// <summary>
    /// Metrics computed. A warning (frames lost, unknown firmware) leads to AnalyzedWithWarnings.
    /// </summary>
    public void CompleteAnalysis(string? warning = null)
    {
        var target = warning == null ? FlightLogStatus.Analyzed : FlightLogStatus.AnalyzedWithWarnings;
        EnsureStatus(target, FlightLogStatus.Analysing);

        Status = target;
        StatusMessage = TruncateMessage(warning);
    }

    /// <summary>
    /// Decoder error or timeout. Figure 11 only shows Decoding → Failed; an unexpected error while
    /// analysing must end in Failed as well. Existing flights are never touched here (NFR-R8).
    /// </summary>
    public void Fail(string reason)
    {
        Check.NotNullOrWhiteSpace(reason, nameof(reason));
        EnsureStatus(FlightLogStatus.Failed, FlightLogStatus.Decoding, FlightLogStatus.Analysing);

        Status = FlightLogStatus.Failed;
        StatusMessage = TruncateMessage(reason);
    }

    public Flight AddFlight(Guid flightId, int number, int indexInLog, Guid droneId, DateTime startTime, HomePoint homePoint)
    {
        if (Flights.Any(f => f.IndexInLog == indexInLog))
        {
            throw new ArgumentException($"Flight {indexInLog} already exists in log {FileName}.", nameof(indexInLog));
        }

        var flight = new Flight(flightId, Id, number, indexInLog, droneId, startTime, homePoint);
        Flights.Add(flight);
        return flight;
    }

    private void EnsureStatus(FlightLogStatus target, params FlightLogStatus[] allowedSources)
    {
        if (!allowedSources.Contains(Status))
        {
            throw new BusinessException(GroundStationDomainErrorCodes.FlightLogInvalidStatusTransition)
                .WithData("FileName", FileName)
                .WithData("From", Status)
                .WithData("To", target);
        }
    }

    private static string? TruncateMessage(string? message)
    {
        return message is { Length: > FlightLogConsts.MaxStatusMessageLength }
            ? message[..FlightLogConsts.MaxStatusMessageLength]
            : message;
    }
}
