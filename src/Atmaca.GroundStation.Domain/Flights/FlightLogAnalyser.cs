using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Atmaca.GroundStation.Analysis;
using Atmaca.GroundStation.Analysis.Flights;
using Atmaca.GroundStation.Flights.Decoding;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;

namespace Atmaca.GroundStation.Flights;

/// <param name="Flights">Flights found in the log, in order.</param>
/// <param name="Warnings">Reasons for AnalyzedWithWarnings (Figure 11: frames lost or unknown firmware, …).</param>
public sealed record FlightLogAnalysisResult(IReadOnlyList<Flight> Flights, IReadOnlyList<string> Warnings)
{
    public string? Warning => Warnings.Count == 0 ? null : string.Join(" ", Warnings);
}

/// <summary>
/// Creates or refreshes the flights of a log from decoded samples (UC-19): one flight per arming, its summary
/// values and its 10 Hz telemetry (CLAUDE.md rule 4). A flight found again by a re-analysis keeps its number and
/// the metadata edited by the users; only the recorded data is replaced.
/// </summary>
public class FlightLogAnalyser : DomainService
{
    private readonly IRepository<Flight, Guid> _flightRepository;
    private readonly IRepository<TelemetrySample> _sampleRepository;

    public FlightLogAnalyser(IRepository<Flight, Guid> flightRepository, IRepository<TelemetrySample> sampleRepository)
    {
        _flightRepository = flightRepository;
        _sampleRepository = sampleRepository;
    }

    /// <param name="log">Loaded with its flights (includeDetails).</param>
    public async Task<FlightLogAnalysisResult> ApplyAsync(FlightLog log, DecodedFlightLog decoded)
    {
        var warnings = new List<string>();
        if (decoded.FirmwareVersion == null)
        {
            warnings.Add("The firmware version is unknown.");
        }

        if (decoded.FramesLostPercent is > 0)
        {
            warnings.Add(string.Format(CultureInfo.InvariantCulture,
                "{0:0.#} % of the frames could not be decoded.", decoded.FramesLostPercent));
        }

        var logStart = decoded.LogStartTime;
        if (logStart == null)
        {
            warnings.Add("The log has no start time; the upload time is used instead.");
        }

        var samples = decoded.Samples;
        var segments = FlightSegmenter.Split(samples);
        if (segments.Count == 0)
        {
            warnings.Add("No arming was found, so the log contains no flight.");
        }

        var nextNumber = (await AsyncExecuter.MaxAsync((await _flightRepository.GetQueryableAsync())
            .Select(f => (int?)f.Number)) ?? 0) + 1;

        var flights = new List<Flight>();
        for (var k = 0; k < segments.Count; k++)
        {
            var segment = segments[k];
            var summary = FlightSummaryCalculator.Calculate(samples, segment);
            var startTime = (logStart ?? log.UploadedAt).AddSeconds(summary.StartTime);
            var home = new HomePoint(summary.HomeLatitude, summary.HomeLongitude, 0);

            var flight = log.Flights.FirstOrDefault(f => f.IndexInLog == k + 1);
            if (flight == null)
            {
                flight = log.AddFlight(GuidGenerator.Create(), nextNumber++, k + 1, log.DroneId, startTime, home);
            }
            else
            {
                flight.SetRecording(startTime, home);
                await _sampleRepository.DeleteDirectAsync(s => s.FlightId == flight.Id);
            }

            flight.SetSummary(summary.Duration, summary.MaxDistance, summary.MaxAltitude, summary.ConsumedMah);
            await _sampleRepository.InsertManyAsync(ToTelemetry(flight.Id, samples, segment));
            flights.Add(flight);
        }

        foreach (var orphan in log.Flights.Where(f => f.IndexInLog > segments.Count).OrderBy(f => f.IndexInLog))
        {
            warnings.Add($"Flight #{orphan.Number} of an earlier analysis is not in the log any more; it was kept unchanged.");
        }

        return new FlightLogAnalysisResult(flights, warnings);
    }

    private static IEnumerable<TelemetrySample> ToTelemetry(Guid flightId, IReadOnlyList<NormalizedSample> samples,
        FlightSegment segment)
    {
        for (var i = segment.Start; i < segment.End; i++)
        {
            var s = samples[i];
            yield return new TelemetrySample(flightId, i - segment.Start, s.Time)
            {
                Armed = s.Armed,
                Latitude = s.Latitude,
                Longitude = s.Longitude,
                Altitude = s.Altitude,
                GroundSpeed = s.GroundSpeed,
                Voltage = s.Voltage,
                Current = s.Current,
                MahDrawn = s.MahDrawn,
                FlightMode = s.FlightMode,
                RthReason = s.RthReason,
                Failsafe = s.Failsafe,
                RcLinkOk = s.RcLinkOk,
                SticksCentered = s.SticksCentered,
                GpsSats = s.GpsSats
            };
        }
    }
}
