using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Atmaca.GroundStation.Analysis.Metrics;
using Atmaca.GroundStation.Analysis.Series;
using Atmaca.GroundStation.Fleet;
using Atmaca.GroundStation.Metrics;
using Atmaca.GroundStation.ParameterSets;
using Atmaca.GroundStation.Permissions;
using Atmaca.GroundStation.Pilots;
using Atmaca.GroundStation.TestSessions;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Data;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;

namespace Atmaca.GroundStation.Flights;

[Authorize(GroundStationPermissions.Flights.Default)]
public class FlightAppService : GroundStationAppService, IFlightAppService
{
    /// <summary>Points per series on the analysis page (NFR-P5).</summary>
    public const int MaxDisplayPoints = 3000;

    private readonly FlightListQuery _flightListQuery;
    private readonly IRepository<Flight, Guid> _flightRepository;
    private readonly IRepository<FlightLog, Guid> _flightLogRepository;
    private readonly IReadOnlyRepository<TelemetrySample> _sampleRepository;
    private readonly IRepository<Pilot, Guid> _pilotRepository;
    private readonly IRepository<Battery, Guid> _batteryRepository;
    private readonly IRepository<Drone, Guid> _droneRepository;
    private readonly IRepository<TestSession, Guid> _testSessionRepository;
    private readonly IRepository<SafetyParameterSet, Guid> _parameterSetRepository;

    public FlightAppService(
        FlightListQuery flightListQuery,
        IRepository<Flight, Guid> flightRepository,
        IRepository<FlightLog, Guid> flightLogRepository,
        IReadOnlyRepository<TelemetrySample> sampleRepository,
        IRepository<Pilot, Guid> pilotRepository,
        IRepository<Battery, Guid> batteryRepository,
        IRepository<Drone, Guid> droneRepository,
        IRepository<TestSession, Guid> testSessionRepository,
        IRepository<SafetyParameterSet, Guid> parameterSetRepository)
    {
        _flightListQuery = flightListQuery;
        _flightRepository = flightRepository;
        _flightLogRepository = flightLogRepository;
        _sampleRepository = sampleRepository;
        _pilotRepository = pilotRepository;
        _batteryRepository = batteryRepository;
        _droneRepository = droneRepository;
        _testSessionRepository = testSessionRepository;
        _parameterSetRepository = parameterSetRepository;
    }

    public async Task<PagedResultDto<FlightListItemDto>> GetListAsync(GetFlightListInput input)
    {
        var (totalCount, items) = await _flightListQuery.GetPageAsync(input, input.SkipCount, input.MaxResultCount);
        return new PagedResultDto<FlightListItemDto>(totalCount, items);
    }

    public async Task<FlightFilterOptionsDto> GetFilterOptionsAsync()
    {
        // Deleted pilots stay filterable: their flights still show who flew them.
        List<Pilot> allPilots;
        using (DataFilter.Disable<ISoftDelete>())
        {
            allPilots = await _pilotRepository.GetListAsync();
        }

        var pilots = allPilots
            .OrderBy(p => p.IsDeleted).ThenBy(p => p.IsErased).ThenBy(p => p.Type).ThenBy(p => p.DisplayName)
            .Select(p => new LookupDto
            {
                Id = p.Id,
                Name = p.IsDeleted ? L["Pilots:DeletedName", p.DisplayName] : p.DisplayName
            })
            .ToList();

        var sessions = await AsyncExecuter.ToListAsync((await _testSessionRepository.GetQueryableAsync())
            .OrderByDescending(s => s.Date)
            .Select(s => new LookupDto { Id = s.Id, Name = s.Name }));

        return new FlightFilterOptionsDto { Pilots = pilots, TestSessions = sessions };
    }

    public async Task<FlightAnalysisDto> GetAnalysisAsync(int number)
    {
        var flight = await AsyncExecuter.FirstOrDefaultAsync(
                         (await _flightRepository.WithDetailsAsync(f => f.Events, f => f.Metrics)).Where(f => f.Number == number))
                     ?? throw new EntityNotFoundException(typeof(Flight), number);
        var log = await _flightLogRepository.GetAsync(flight.FlightLogId, includeDetails: false);

        var dto = new FlightAnalysisDto
        {
            Id = flight.Id,
            Number = flight.Number,
            IndexInLog = flight.IndexInLog,
            StartTime = flight.StartTime,
            Duration = flight.Duration,
            MaxDistance = flight.MaxDistance,
            MaxAltitude = flight.MaxAltitude,
            ConsumedMah = flight.ConsumedMah,
            OverallResult = flight.OverallResult,
            Notes = flight.Notes,
            Tags = flight.Tags,
            HomeLatitude = flight.HomePoint.Latitude,
            HomeLongitude = flight.HomePoint.Longitude,
            FlightLogId = log.Id,
            LogFileName = log.FileName,
            LogStatus = log.Status,
            LogStatusMessage = log.StatusMessage,
            ParameterSetChosenAtUpload = log.SafetyParameterSetId != null,
            IsSynthetic = flight.IsSynthetic,
            Metrics = OrderByCatalogue(flight.Metrics)
                .Select(m => new FlightMetricDto
                {
                    Name = m.Name, Value = m.Value, Unit = m.Unit, Threshold = m.Threshold, Passed = m.Passed
                })
                .ToList(),
            Events = flight.Events.OrderBy(e => e.Time)
                .Select(e => new FlightEventDto
                {
                    Time = e.Time, Type = e.Type, Reason = e.Reason, Latitude = e.Latitude, Longitude = e.Longitude
                })
                .ToList()
        };

        // History keeps showing what was flown, even after the pilot, battery, drone or session was deleted.
        using (DataFilter.Disable<ISoftDelete>())
        {
            var pilot = flight.PilotId == null ? null : await _pilotRepository.FindAsync(flight.PilotId.Value);
            dto.PilotName = pilot?.DisplayName;
            dto.PilotType = pilot?.Type;
            dto.BatteryLabel = flight.BatteryId == null ? null : (await _batteryRepository.FindAsync(flight.BatteryId.Value))?.Label;
            dto.DroneName = (await _droneRepository.FindAsync(flight.DroneId))?.Name ?? "–";
            var session = flight.TestSessionId == null ? null : await _testSessionRepository.FindAsync(flight.TestSessionId.Value);
            dto.TestSessionId = session?.Id;
            dto.TestSessionName = session?.Name;
        }

        var set = flight.SafetyParameterSetId == null ? null : await _parameterSetRepository.FindAsync(flight.SafetyParameterSetId.Value);
        if (set != null)
        {
            dto.ParameterSet = new FlightParameterSetDto
            {
                Id = set.Id,
                Name = set.Name,
                Version = set.Version,
                Type = set.Type,
                FenceRadius = set.FenceRule.RadiusR,
                ReleaseRadius = set.FenceRule.ReleaseRadius,
                FenceAltitude = set.FenceRule.AltitudeH
            };
        }

        var track = await GetTrackAsync(flight.Id);
        if (track != null)
        {
            var t0 = track[0].Time;
            var touchdown = LastArmed(track);
            dto.TouchdownLatitude = track[touchdown].Latitude;
            dto.TouchdownLongitude = track[touchdown].Longitude;
            var keep = flight.Events.Select(e => track.IndexClosestTo(t0 + e.Time)).Append(touchdown);
            dto.Telemetry = ToTelemetry(track, TrackDownsampler.Select(track, MaxDisplayPoints, keep));
        }

        return dto;
    }

    public async Task<FlightSegmentStatisticsDto?> GetSegmentStatisticsAsync(Guid id, double from, double to)
    {
        var track = await GetTrackAsync(id);
        if (track == null)
        {
            return null;
        }

        var t0 = track[0].Time;
        var stats = SegmentStatistics.Calculate(track, t0 + from, t0 + to);
        return stats == null
            ? null
            : new FlightSegmentStatisticsDto
            {
                From = stats.Start - t0,
                To = stats.End - t0,
                SampleCount = stats.SampleCount,
                DistanceTravelled = stats.DistanceTravelled,
                MaxDistance = stats.MaxDistance,
                MinAltitude = stats.MinAltitude,
                MaxAltitude = stats.MaxAltitude,
                MeanAltitude = stats.MeanAltitude,
                MaxGroundSpeed = stats.MaxGroundSpeed,
                MeanGroundSpeed = stats.MeanGroundSpeed,
                MinVoltage = stats.MinVoltage,
                MaxCurrent = stats.MaxCurrent,
                MeanCurrent = stats.MeanCurrent,
                ChargeUsed = stats.ChargeUsed
            };
    }

    [Authorize(GroundStationPermissions.Flights.Edit)]
    public async Task<UpdateFlightNotesDto> UpdateNotesAsync(Guid id, UpdateFlightNotesDto input)
    {
        var flight = await _flightRepository.GetAsync(id, includeDetails: false);
        flight.SetNotes(string.IsNullOrWhiteSpace(input.Notes) ? null : input.Notes.Trim());
        flight.SetTags(NormalizeTags(input.Tags));
        await _flightRepository.UpdateAsync(flight);
        return new UpdateFlightNotesDto { Notes = flight.Notes, Tags = flight.Tags };
    }

    /// <summary>"hover,  PID , ,Hover" → "hover, PID".</summary>
    private static string? NormalizeTags(string? tags)
    {
        var distinct = (tags ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        return distinct.Count == 0 ? null : string.Join(", ", distinct);
    }

    private async Task<FlightTrack?> GetTrackAsync(Guid flightId)
    {
        var samples = await AsyncExecuter.ToListAsync((await _sampleRepository.GetQueryableAsync())
            .Where(s => s.FlightId == flightId)
            .OrderBy(s => s.Index)
            .Select(TelemetrySample.ToNormalizedSample));
        return samples.Count == 0 ? null : new FlightTrack(samples);
    }

    private static int LastArmed(FlightTrack track)
    {
        for (var i = track.Count - 1; i >= 0; i--)
        {
            if (track[i].Armed)
            {
                return i;
            }
        }

        return track.Count - 1;
    }

    private static FlightTelemetryDto ToTelemetry(FlightTrack track, IReadOnlyList<int> indices)
    {
        var t0 = track[0].Time;
        var mah0 = track[0].MahDrawn;
        double[] Column(Func<int, double> value, int digits) =>
            indices.Select(i => Math.Round(value(i), digits)).ToArray();

        return new FlightTelemetryDto
        {
            SampleCount = track.Count,
            Time = Column(i => track[i].Time - t0, 2),
            Latitude = Column(i => track[i].Latitude, 7),
            Longitude = Column(i => track[i].Longitude, 7),
            Altitude = Column(i => track[i].Altitude, 2),
            GroundSpeed = Column(i => track[i].GroundSpeed, 2),
            Distance = Column(track.Distance, 2),
            Voltage = Column(i => track[i].Voltage, 2),
            Current = Column(i => track[i].Current, 2),
            Charge = Column(i => track[i].MahDrawn - mah0, 1),
            Mode = indices.Select(i => track[i].FlightMode).ToArray()
        };
    }

    private static IEnumerable<PerformanceMetric> OrderByCatalogue(IEnumerable<PerformanceMetric> metrics)
    {
        var order = MetricDefinitions.All.Select(d => d.Name).ToList();
        return metrics.OrderBy(m => order.IndexOf(m.Name) is var i and >= 0 ? i : int.MaxValue).ThenBy(m => m.Name);
    }
}
