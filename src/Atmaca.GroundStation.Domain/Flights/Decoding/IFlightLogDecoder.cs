using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Atmaca.GroundStation.Analysis;

namespace Atmaca.GroundStation.Flights.Decoding;

/// <summary>
/// Turns an uploaded file into normalized samples (the "Parsing" layer of CLAUDE.md). One implementation per file
/// type; <see cref="FlightLogDecoderSelector"/> picks it by the file extension.
/// </summary>
public interface IFlightLogDecoder
{
    /// <summary>Lower-case extensions including the dot, e.g. ".csv".</summary>
    IReadOnlyCollection<string> Extensions { get; }

    /// <exception cref="LogFormatException">The content cannot be read (message for the user).</exception>
    /// <exception cref="DecoderUnavailableException">The decoder for this file type is not available.</exception>
    Task<DecodedFlightLog> DecodeAsync(Stream content, string fileName, CancellationToken cancellationToken);
}

/// <param name="Samples">Normalized samples of the whole log, ordered by time.</param>
/// <param name="FirmwareVersion">From the log header; null if the file does not say.</param>
/// <param name="LogStartTime">UTC time of the first sample; null if the file does not say.</param>
/// <param name="FramesLostPercent">Share of frames the decoder had to skip; null if unknown.</param>
/// <param name="IsSynthetic">
/// The samples did not come from a flight controller (normalized CSV import): the flights are marked synthetic and
/// do not count for the success criteria by default.
/// </param>
public sealed record DecodedFlightLog(
    IReadOnlyList<NormalizedSample> Samples,
    string? FirmwareVersion,
    DateTime? LogStartTime,
    double? FramesLostPercent,
    bool IsSynthetic = false);

/// <summary>The decoder needed for a file type cannot run (not installed, not integrated yet).</summary>
public class DecoderUnavailableException : Exception
{
    public DecoderUnavailableException(string message)
        : base(message)
    {
    }
}
