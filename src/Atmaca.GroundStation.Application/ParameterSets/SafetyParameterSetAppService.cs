using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Atmaca.GroundStation.Analysis.Metrics;
using Atmaca.GroundStation.Fleet;
using Atmaca.GroundStation.Flights;
using Atmaca.GroundStation.Metrics;
using Atmaca.GroundStation.Permissions;
using Atmaca.GroundStation.Pilots;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Data;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;

namespace Atmaca.GroundStation.ParameterSets;

[Authorize(GroundStationPermissions.ParameterSets.Default)]
public class SafetyParameterSetAppService : GroundStationAppService, ISafetyParameterSetAppService
{
    /// <summary>UC-23 23.0.E2.</summary>
    public const int MinimumFlightsForReturnCost = 3;

    private ParameterSetLoadQuery LoadQuery => LazyServiceProvider.LazyGetRequiredService<ParameterSetLoadQuery>();

    private readonly IRepository<SafetyParameterSet, Guid> _parameterSetRepository;
    private readonly IRepository<ConfigurationScript, Guid> _scriptRepository;
    private readonly IRepository<Pilot, Guid> _pilotRepository;
    private readonly IRepository<Flight, Guid> _flightRepository;
    private readonly IRepository<Battery, Guid> _batteryRepository;
    private readonly IRepository<Drone, Guid> _droneRepository;
    private readonly IIdentityUserRepository _userRepository;
    private readonly SafetyParameterSetManager _parameterSetManager;

    public SafetyParameterSetAppService(
        IRepository<SafetyParameterSet, Guid> parameterSetRepository,
        IRepository<ConfigurationScript, Guid> scriptRepository,
        IRepository<Pilot, Guid> pilotRepository,
        IRepository<Flight, Guid> flightRepository,
        IRepository<Battery, Guid> batteryRepository,
        IRepository<Drone, Guid> droneRepository,
        IIdentityUserRepository userRepository,
        SafetyParameterSetManager parameterSetManager)
    {
        _parameterSetRepository = parameterSetRepository;
        _scriptRepository = scriptRepository;
        _pilotRepository = pilotRepository;
        _flightRepository = flightRepository;
        _batteryRepository = batteryRepository;
        _droneRepository = droneRepository;
        _userRepository = userRepository;
        _parameterSetManager = parameterSetManager;
    }

    public async Task<ListResultDto<SafetyParameterSetListItemDto>> GetListAsync()
    {
        // A handful of sets with a few versions each: grouping in memory is simpler than SQL window functions.
        var versions = await _parameterSetRepository.GetListAsync();
        var pilots = await _pilotRepository.GetListAsync(p => p.SafetyParameterSetId != null);
        var loads = await LoadQuery.GetAsync();

        var items = versions
            .GroupBy(v => v.Name)
            .Select(group =>
            {
                var latest = group.MaxBy(v => v.Version)!;
                var versionIds = group.Select(v => v.Id).ToHashSet();
                return new SafetyParameterSetListItemDto
                {
                    Id = latest.Id,
                    Name = latest.Name,
                    Type = latest.Type,
                    Version = latest.Version,
                    AssignedPilots = AssignedTo(pilots, versionIds),
                    RadiusR = latest.FenceRule.RadiusR,
                    AltitudeH = latest.FenceRule.AltitudeH,
                    RthAltitude = latest.ReturnSettings.RthAltitude,
                    UpdatedAt = latest.CreationTime,
                    Drones = loads(latest.Name)
                };
            })
            .OrderBy(s => s.Type).ThenBy(s => s.Name, StringComparer.CurrentCulture)
            .ToList();

        return new ListResultDto<SafetyParameterSetListItemDto>(items);
    }

    public async Task<SafetyParameterSetDto> GetAsync(Guid id)
    {
        var set = await _parameterSetRepository.GetAsync(id);
        var versions = (await _parameterSetRepository.GetListAsync(s => s.Name == set.Name))
            .OrderByDescending(s => s.Version)
            .ToList();
        var versionIds = versions.Select(v => v.Id).ToList();
        var scriptCounts = (await _scriptRepository.GetListAsync(s => versionIds.Contains(s.SafetyParameterSetId)))
            .GroupBy(s => s.SafetyParameterSetId)
            .ToDictionary(g => g.Key, g => g.Count());
        var pilots = await _pilotRepository.GetListAsync(p => p.SafetyParameterSetId != null
                                                              && versionIds.Contains(p.SafetyParameterSetId.Value));

        var dto = new SafetyParameterSetDto
        {
            Id = set.Id,
            Name = set.Name,
            Type = set.Type,
            Version = set.Version,
            LatestVersion = versions[0].Version,
            CreatedAt = set.CreationTime,
            CreatedBy = await GetUserNameAsync(set.CreatorId),
            Values = ToValues(set.FenceRule, set.BatteryRthRule, set.ReturnSettings),
            AssignedPilots = AssignedTo(pilots, versionIds.ToHashSet()),
            Drones = (await LoadQuery.GetAsync())(set.Name)
        };

        foreach (var version in versions)
        {
            dto.Versions.Add(new SafetyParameterSetVersionDto
            {
                Id = version.Id,
                Version = version.Version,
                CreatedAt = version.CreationTime,
                CreatedBy = await GetUserNameAsync(version.CreatorId),
                ScriptCount = scriptCounts.GetValueOrDefault(version.Id)
            });
        }

        return dto;
    }

    public Task<SafetyParameterValuesDto> GetDefaultsAsync(PilotType type)
    {
        return Task.FromResult(ToValues(SafetyParameterSetDefaults.Fence(type), SafetyParameterSetDefaults.Battery(),
            SafetyParameterSetDefaults.Return(type)));
    }

    public Task<List<ParameterViolationDto>> ValidateAsync(ValidateSafetyParameterSetDto input)
    {
        var (fence, battery, settings) = FromValues(input.Values);
        return Task.FromResult(SafetyParameterSetValidator.Validate(input.Type, fence, battery, settings)
            .Select(v => new ParameterViolationDto { Field = v.Field, Message = v.Message })
            .ToList());
    }

    [Authorize(GroundStationPermissions.ParameterSets.Edit)]
    public async Task<SafetyParameterSetDto> CreateAsync(CreateSafetyParameterSetDto input)
    {
        var (fence, battery, settings) = FromValues(input.Values);
        var set = await _parameterSetManager.CreateAsync(input.Name, input.Type, fence, battery, settings);
        await _parameterSetRepository.InsertAsync(set, autoSave: true);
        return await GetAsync(set.Id);
    }

    [Authorize(GroundStationPermissions.ParameterSets.Edit)]
    public async Task<SafetyParameterSetDto> CreateVersionAsync(Guid id, SafetyParameterValuesDto values)
    {
        var current = await _parameterSetRepository.GetAsync(id);
        var (fence, battery, settings) = FromValues(values);
        var next = await _parameterSetManager.CreateNextVersionAsync(current, fence, battery, settings);
        await _parameterSetRepository.InsertAsync(next, autoSave: true);
        return await GetAsync(next.Id);
    }

    public async Task<ReturnCostSuggestionDto> GetReturnCostSuggestionAsync(GetReturnCostSuggestionInput input)
    {
        var drone = await GetDroneAsync(input.DroneId);
        var capacity = (int)Math.Round(input.NominalCapacity);

        List<ReturnCostFlightDto> flights;
        using (DataFilter.Disable<ISoftDelete>())
        {
            // Battery type = nominal capacity; the return cost of each RTH is stored by the analysis (UC-19).
            var query =
                from f in await _flightRepository.GetQueryableAsync()
                from m in f.Metrics
                join b in await _batteryRepository.GetQueryableAsync() on f.BatteryId equals (Guid?)b.Id
                where m.Name == MetricNames.ReturnCost && m.Value > 0 && f.DroneId == drone.Id && b.NominalCapacity == capacity
                orderby f.StartTime descending
                select new ReturnCostFlightDto
                {
                    Number = f.Number,
                    StartTime = f.StartTime,
                    BatteryLabel = b.Label,
                    ReturnCost = m.Value,
                    ReturnDistance = f.Metrics.Where(d => d.Name == MetricNames.ReturnDistance).Select(d => (double?)d.Value).FirstOrDefault(),
                    ReturnCharge = f.Metrics.Where(c => c.Name == MetricNames.ReturnCharge).Select(c => (double?)c.Value).FirstOrDefault()
                };
            flights = await AsyncExecuter.ToListAsync(query);
        }

        var (median, _) = FlightMetrics.EstimateReturnCost(flights.Select(f => (double?)f.ReturnCost),
            MinimumFlightsForReturnCost);
        return new ReturnCostSuggestionDto
        {
            Median = median == null ? null : Math.Round(median.Value, 2),
            MinimumFlights = MinimumFlightsForReturnCost,
            DroneName = drone.Name,
            NominalCapacity = capacity,
            Min = flights.Count == 0 ? null : flights.Min(f => f.ReturnCost),
            Max = flights.Count == 0 ? null : flights.Max(f => f.ReturnCost),
            Flights = flights
        };
    }

    private async Task<Drone> GetDroneAsync(Guid? droneId)
    {
        if (droneId != null)
        {
            return await _droneRepository.GetAsync(droneId.Value);
        }

        var drones = await _droneRepository.GetListAsync();
        return drones.Count == 1
            ? drones[0]
            : throw new UserFriendlyException(drones.Count == 0 ? "No drone is recorded yet." : "Choose the drone.");
    }

    private static List<string> AssignedTo(IEnumerable<Pilot> pilots, ISet<Guid> versionIds) =>
        pilots
            .Where(p => versionIds.Contains(p.SafetyParameterSetId!.Value))
            .OrderBy(p => p.IsErased).ThenBy(p => p.Type).ThenBy(p => p.DisplayName)
            .Select(p => p.DisplayName)
            .ToList();

    private async Task<string?> GetUserNameAsync(Guid? userId)
    {
        if (userId == null)
        {
            return null;
        }

        using (DataFilter.Disable<ISoftDelete>())
        {
            return (await _userRepository.FindAsync(userId.Value, includeDetails: false))?.UserName;
        }
    }

    internal static SafetyParameterValuesDto ToValues(FenceRule fence, BatteryRthRule battery, ReturnSettings settings) => new()
    {
        RadiusR = fence.RadiusR,
        AltitudeH = fence.AltitudeH,
        ReleaseMarginM = fence.ReleaseMarginM,
        FenceConfirmTime = fence.ConfirmTime,
        NominalCapacityC = battery.NominalCapacityC,
        LandingReservePercent = Math.Round(battery.LandingReserveR * 100, 6),
        LandingAllowanceL = battery.LandingAllowanceL,
        ReturnCostK = battery.ReturnCostK,
        BatteryConfirmTime = battery.ConfirmTime,
        WarningTime = battery.WarningTime,
        CriticalCellVoltage = battery.CriticalCellVoltage,
        RthAltitude = settings.RthAltitude,
        FenceReturnAltitude = settings.FenceReturnAltitude,
        TrackbackDistance = settings.TrackbackDistance,
        SlowdownAltitude = settings.SlowdownAltitude,
        LandingSpeedHigh = settings.LandingSpeedHigh,
        LandingSpeedLow = settings.LandingSpeedLow,
        FailsafeMinDistance = settings.FailsafeMinDistance,
        GlobalMaxAltitude = settings.GlobalMaxAltitude,
        EasyMaxSpeed = settings.EasyMaxSpeed,
        EasyMaxClimbRate = settings.EasyMaxClimbRate
    };

    internal static (FenceRule Fence, BatteryRthRule Battery, ReturnSettings Settings) FromValues(SafetyParameterValuesDto v) =>
    (
        new FenceRule(v.RadiusR, v.AltitudeH, v.ReleaseMarginM, v.FenceConfirmTime),
        new BatteryRthRule(v.NominalCapacityC, v.LandingReservePercent / 100, v.LandingAllowanceL, v.ReturnCostK,
            v.BatteryConfirmTime, v.WarningTime, v.CriticalCellVoltage),
        new ReturnSettings(v.RthAltitude, v.FenceReturnAltitude, v.TrackbackDistance, v.SlowdownAltitude,
            v.LandingSpeedHigh, v.LandingSpeedLow, v.FailsafeMinDistance, v.GlobalMaxAltitude, v.EasyMaxSpeed,
            v.EasyMaxClimbRate)
    );
}
