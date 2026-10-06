using System;
using System.Collections.Generic;
using System.Linq;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace Atmaca.GroundStation.Flights;

/// <summary>
/// An uploaded blackbox file (aggregate root). Keeps the original file reference, its checksum and the
/// processing status; contains one flight per arming period. The uploader is <c>CreatorId</c>.
/// The metadata entered at upload (drone, pilot, battery, session, set, notes; UC-18) is kept here and copied to
/// every flight found in the log, also when the log is analysed again later; the flights can then be edited one by one.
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

    /// <summary>Time of the last successful analysis, from the start of decoding to the stored metrics (SC-9, NFR-P5).</summary>
    public TimeSpan? AnalysisDuration { get; private set; }

    /// <summary>
    /// Not recorded by a flight controller: demo data or a normalized CSV import. Its flights do not count for the
    /// success criteria unless synthetic data is included, and the log never counts for SC-9.
    /// </summary>
    public bool IsSynthetic { get; private set; }

    public Guid DroneId { get; private set; }

    public Guid? PilotId { get; private set; }

    public Guid? BatteryId { get; private set; }

    public Guid? TestSessionId { get; private set; }

    public Guid? SafetyParameterSetId { get; private set; }

    public string? Notes { get; private set; }

    public ICollection<Flight> Flights { get; private set; }

    protected FlightLog()
    {
        FileName = null!;
        Checksum = null!;
        BlobName = null!;
        Flights = new List<Flight>();
    }

    public FlightLog(Guid id, string fileName, string checksum, long fileSize, string blobName, DateTime uploadedAt,
        Guid droneId)
        : base(id)
    {
        DroneId = droneId;
        FileName = Check.NotNullOrWhiteSpace(fileName, nameof(fileName), FlightLogConsts.MaxFileNameLength);
        Checksum = Check.NotNullOrWhiteSpace(checksum, nameof(checksum),
            FlightLogConsts.ChecksumLength, FlightLogConsts.ChecksumLength);
        FileSize = fileSize >= 0 ? fileSize : throw new ArgumentOutOfRangeException(nameof(fileSize));
        BlobName = Check.NotNullOrWhiteSpace(blobName, nameof(blobName), FlightLogConsts.MaxBlobNameLength);
        UploadedAt = uploadedAt;
        Status = FlightLogStatus.Uploaded;
        Flights = new List<Flight>();
    }

    /// <summary>
    /// Metadata of the upload form, applied to the flights by every analysis. Without a set, each flight is evaluated
    /// with the set version loaded on the drone at the time of the flight (<c>LoadedParameterSetProvider</c>).
    /// </summary>
    public FlightLog SetUploadInfo(Guid? pilotId, Guid? batteryId, Guid? testSessionId, Guid? safetyParameterSetId,
        string? notes)
    {
        PilotId = pilotId;
        BatteryId = batteryId;
        TestSessionId = testSessionId;
        SafetyParameterSetId = safetyParameterSetId;
        Notes = Check.Length(notes, nameof(notes), FlightLogConsts.MaxNotesLength);
        return this;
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
    /// <param name="isSynthetic">The decoder did not read a flight controller log (see <see cref="IsSynthetic"/>).</param>
    public void StartAnalysing(string? firmwareVersion, double? framesLostPercent, bool isSynthetic = false)
    {
        EnsureStatus(FlightLogStatus.Analysing, FlightLogStatus.Decoding);

        FirmwareVersion = Check.Length(firmwareVersion, nameof(firmwareVersion), FlightLogConsts.MaxFirmwareVersionLength);
        FramesLostPercent = framesLostPercent;
        IsSynthetic = isSynthetic;
        Status = FlightLogStatus.Analysing;
    }

    /// <summary>
    /// Metrics computed. A warning (frames lost, unknown firmware) leads to AnalyzedWithWarnings.
    /// </summary>
    /// <param name="duration">From the start of decoding to the end of the analysis (SC-9).</param>
    public void CompleteAnalysis(string? warning = null, TimeSpan? duration = null)
    {
        var target = warning == null ? FlightLogStatus.Analyzed : FlightLogStatus.AnalyzedWithWarnings;
        EnsureStatus(target, FlightLogStatus.Analysing);

        Status = target;
        StatusMessage = TruncateMessage(warning);
        AnalysisDuration = duration;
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

        var flight = new Flight(flightId, Id, number, indexInLog, droneId, startTime, homePoint)
            .LinkPilot(PilotId)
            .LinkBattery(BatteryId)
            .LinkTestSession(TestSessionId)
            .UseParameterSet(SafetyParameterSetId)
            .MarkSynthetic(IsSynthetic)
            .SetNotes(Notes);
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
