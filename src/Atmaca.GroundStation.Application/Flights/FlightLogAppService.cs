using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Atmaca.GroundStation.Analysis;
using Atmaca.GroundStation.Fleet;
using Atmaca.GroundStation.Flights.Decoding;
using Atmaca.GroundStation.ParameterSets;
using Atmaca.GroundStation.Permissions;
using Atmaca.GroundStation.Pilots;
using Atmaca.GroundStation.TestSessions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Logging;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Content;
using Volo.Abp.Data;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;
using Volo.Abp.Uow;

namespace Atmaca.GroundStation.Flights;

[Authorize(GroundStationPermissions.Flights.Default)]
public class FlightLogAppService : GroundStationAppService, IFlightLogAppService
{
    /// <summary>NFR-P5: a 10-minute log is decoded and analysed within 60 s.</summary>
    private static readonly TimeSpan DecodeTimeout = TimeSpan.FromSeconds(60);

    /// <summary>A log left in Decoding/Analysing for longer was interrupted (e.g. the server restarted).</summary>
    private static readonly TimeSpan InterruptedAfter = TimeSpan.FromMinutes(10);

    private readonly IRepository<FlightLog, Guid> _flightLogRepository;
    private readonly IRepository<Flight, Guid> _flightRepository;
    private readonly IRepository<Drone, Guid> _droneRepository;
    private readonly IRepository<Pilot, Guid> _pilotRepository;
    private readonly IRepository<Battery, Guid> _batteryRepository;
    private readonly IRepository<TestSession, Guid> _testSessionRepository;
    private readonly IRepository<SafetyParameterSet, Guid> _parameterSetRepository;
    private readonly IIdentityUserRepository _userRepository;
    private readonly FlightLogManager _flightLogManager;
    private readonly FlightLogAnalyser _flightLogAnalyser;
    private readonly FlightLogDecoderSelector _decoderSelector;

    public FlightLogAppService(
        IRepository<FlightLog, Guid> flightLogRepository,
        IRepository<Flight, Guid> flightRepository,
        IRepository<Drone, Guid> droneRepository,
        IRepository<Pilot, Guid> pilotRepository,
        IRepository<Battery, Guid> batteryRepository,
        IRepository<TestSession, Guid> testSessionRepository,
        IRepository<SafetyParameterSet, Guid> parameterSetRepository,
        IIdentityUserRepository userRepository,
        FlightLogManager flightLogManager,
        FlightLogAnalyser flightLogAnalyser,
        FlightLogDecoderSelector decoderSelector)
    {
        _flightLogRepository = flightLogRepository;
        _flightRepository = flightRepository;
        _droneRepository = droneRepository;
        _pilotRepository = pilotRepository;
        _batteryRepository = batteryRepository;
        _testSessionRepository = testSessionRepository;
        _parameterSetRepository = parameterSetRepository;
        _userRepository = userRepository;
        _flightLogManager = flightLogManager;
        _flightLogAnalyser = flightLogAnalyser;
        _decoderSelector = decoderSelector;
    }

    [Authorize(GroundStationPermissions.Flights.Upload)]
    public async Task<FlightLogUploadOptionsDto> GetUploadOptionsAsync()
    {
        var drones = await _droneRepository.GetListAsync();
        var pilots = await _pilotRepository.GetListAsync(p => !p.IsErased);
        var batteries = await _batteryRepository.GetListAsync();
        var sessions = await _testSessionRepository.GetListAsync(s => s.Status != TestSessionStatus.Cancelled);
        var sets = await _parameterSetRepository.GetListAsync();
        var latestIds = sets.GroupBy(s => s.Name).Select(g => g.MaxBy(s => s.Version)!.Id).ToHashSet();
        var loaded = await LazyServiceProvider.LazyGetRequiredService<LoadedParameterSetProvider>().GetLastLoadedAsync();

        return new FlightLogUploadOptionsDto
        {
            Drones = drones.OrderBy(d => d.Name).Select(d => new LookupDto { Id = d.Id, Name = d.Name }).ToList(),
            Pilots = pilots
                .OrderBy(p => p.Type).ThenBy(p => p.DisplayName)
                .Select(p => new UploadPilotDto
                {
                    Id = p.Id, Name = p.DisplayName, Type = p.Type, SafetyParameterSetId = p.SafetyParameterSetId
                })
                .ToList(),
            Batteries = batteries
                .OrderBy(b => b.Label)
                .Select(b => new LookupDto { Id = b.Id, Name = $"{b.Label} · {b.CellCount}S {b.NominalCapacity} mAh" })
                .ToList(),
            TestSessions = sessions
                .OrderByDescending(s => s.Date)
                .Select(s => new UploadTestSessionDto { Id = s.Id, Name = s.Name, Date = s.Date })
                .ToList(),
            ParameterSets = sets
                .OrderBy(s => s.Type).ThenBy(s => s.Name, StringComparer.CurrentCulture).ThenByDescending(s => s.Version)
                .Select(s => new ParameterSetLookupDto
                {
                    Id = s.Id, Name = s.Name, Version = s.Version, Type = s.Type, IsLatest = latestIds.Contains(s.Id)
                })
                .ToList(),
            Extensions = _decoderSelector.Extensions.ToList(),
            LoadedSets = loaded
                .GroupBy(l => l.DroneId)
                .Select(g => g.OrderBy(l => l.RecordedAt).ThenBy(l => l.GeneratedAt).Last())
                .Select(l => new DroneLoadedSetDto
                {
                    DroneId = l.DroneId, SetId = l.SetId, SetName = l.SetName, Version = l.Version, GeneratedAt = l.GeneratedAt
                })
                .ToList()
        };
    }

    [Authorize(GroundStationPermissions.Flights.Upload)]
    public async Task<FlightLogDto> UploadAsync(UploadFlightLogDto input)
    {
        var droneId = input.DroneId ?? await GetOnlyDroneIdAsync();
        if (input.TestSessionId is { } sessionId)
        {
            var session = await _testSessionRepository.GetAsync(sessionId);
            if (session.Status == TestSessionStatus.Cancelled)
            {
                throw new BusinessException(GroundStationDomainErrorCodes.TestSessionCancelled).WithData("Name", session.Name);
            }
        }

        await using var content = input.File.GetStream();
        var log = await _flightLogManager.CreateAsync(input.File.FileName ?? "flight-log", content, droneId);
        log.SetUploadInfo(input.PilotId, input.BatteryId, input.TestSessionId, input.SafetyParameterSetId, input.Notes);

        await _flightLogRepository.InsertAsync(log, autoSave: true);
        return await MapAsync(log, hasOriginal: true);
    }

    /// <remarks>
    /// Each stage is committed on its own so that the status of Figure 11 is visible while the log is processed.
    /// The flights are written in one transaction with the final status.
    /// </remarks>
    [Authorize(GroundStationPermissions.Flights.Upload)]
    [UnitOfWork(IsDisabled = true)]
    public async Task<FlightLogDto> AnalyseAsync(Guid id)
    {
        FlightLog log;
        using (var uow = UnitOfWorkManager.Begin(requiresNew: true))
        {
            log = await _flightLogRepository.GetAsync(id, includeDetails: false);
            if (!await _flightLogManager.HasOriginalAsync(log))
            {
                throw new BusinessException(GroundStationDomainErrorCodes.FlightLogOriginalMissing)
                    .WithData("FileName", log.FileName);
            }

            if (log.Status is FlightLogStatus.Decoding or FlightLogStatus.Analysing &&
                Clock.Now - (log.LastModificationTime ?? log.CreationTime) > InterruptedAfter)
            {
                log.Fail("The previous analysis was interrupted.");
            }

            log.StartDecoding();
            await _flightLogRepository.UpdateAsync(log);
            await uow.CompleteAsync();
        }

        var stopwatch = Stopwatch.StartNew();

        DecodedFlightLog decoded;
        try
        {
            decoded = await DecodeAsync(log);
        }
        catch (Exception exception) when (exception is LogFormatException or DecoderUnavailableException)
        {
            await FailAsync(id, exception.Message);
            return await GetInNewUnitOfWorkAsync(id);
        }
        catch (OperationCanceledException)
        {
            await FailAsync(id, $"Decoding took longer than {DecodeTimeout.TotalSeconds:0} s and was stopped.");
            return await GetInNewUnitOfWorkAsync(id);
        }

        using (var uow = UnitOfWorkManager.Begin(requiresNew: true))
        {
            log = await _flightLogRepository.GetAsync(id, includeDetails: false);
            log.StartAnalysing(decoded.FirmwareVersion, decoded.FramesLostPercent, decoded.IsSynthetic);
            await _flightLogRepository.UpdateAsync(log);
            await uow.CompleteAsync();
        }

        try
        {
            using var uow = UnitOfWorkManager.Begin(requiresNew: true, isTransactional: true);
            log = await _flightLogRepository.GetAsync(id, includeDetails: true);
            var result = await _flightLogAnalyser.ApplyAsync(log, decoded);
            log.CompleteAnalysis(result.Warning, stopwatch.Elapsed);
            await _flightLogRepository.UpdateAsync(log);
            await uow.CompleteAsync();
        }
        catch (Exception exception)
        {
            Logger.LogException(exception);
            await FailAsync(id, "The analysis failed: " + exception.Message);
        }

        return await GetInNewUnitOfWorkAsync(id);
    }

    public async Task<PagedResultDto<FlightLogDto>> GetListAsync(PagedResultRequestDto input)
    {
        var query = (await _flightLogRepository.GetQueryableAsync()).OrderByDescending(l => l.UploadedAt);
        var totalCount = await AsyncExecuter.CountAsync(query);
        var logs = await AsyncExecuter.ToListAsync(query.Skip(input.SkipCount).Take(input.MaxResultCount));

        var items = new List<FlightLogDto>();
        foreach (var log in logs)
        {
            items.Add(await MapAsync(log, await _flightLogManager.HasOriginalAsync(log)));
        }

        return new PagedResultDto<FlightLogDto>(totalCount, items);
    }

    public async Task<FlightLogDto> GetAsync(Guid id)
    {
        var log = await _flightLogRepository.GetAsync(id, includeDetails: false);
        return await MapAsync(log, await _flightLogManager.HasOriginalAsync(log));
    }

    public async Task<IRemoteStreamContent> GetOriginalFileAsync(Guid id)
    {
        var log = await _flightLogRepository.GetAsync(id, includeDetails: false);
        var stream = await _flightLogManager.GetOriginalOrNullAsync(log)
                     ?? throw new BusinessException(GroundStationDomainErrorCodes.FlightLogOriginalMissing)
                         .WithData("FileName", log.FileName);
        return new RemoteStreamContent(stream, log.FileName, "application/octet-stream");
    }

    [Authorize(GroundStationPermissions.Flights.Delete)]
    public async Task DeleteAsync(Guid id)
    {
        // Flights, events and metrics are deleted with the log; telemetry by the database (cascade).
        var log = await _flightLogRepository.GetAsync(id, includeDetails: true);
        await _flightLogRepository.DeleteAsync(log, autoSave: true);
        await _flightLogManager.DeleteOriginalAsync(log);
    }

    private async Task<DecodedFlightLog> DecodeAsync(FlightLog log)
    {
        await using var content = await _flightLogManager.ReadVerifiedOriginalAsync(log)
                                  ?? throw new LogFormatException(
                                      "The stored file no longer matches the checksum taken at upload, so it was not analysed (NFR-R8).");
        var decoder = _decoderSelector.Find(log.FileName)
                      ?? throw new LogFormatException($"No decoder accepts the file type of {log.FileName}.");

        using var timeout = new CancellationTokenSource(DecodeTimeout);
        return await decoder.DecodeAsync(content, log.FileName, timeout.Token);
    }

    private async Task FailAsync(Guid id, string reason)
    {
        using var uow = UnitOfWorkManager.Begin(requiresNew: true);
        var log = await _flightLogRepository.GetAsync(id, includeDetails: false);
        log.Fail(reason);
        await _flightLogRepository.UpdateAsync(log);
        await uow.CompleteAsync();
    }

    private async Task<FlightLogDto> GetInNewUnitOfWorkAsync(Guid id)
    {
        using var uow = UnitOfWorkManager.Begin(requiresNew: true);
        var dto = await GetAsync(id);
        await uow.CompleteAsync();
        return dto;
    }

    private async Task<Guid> GetOnlyDroneIdAsync()
    {
        var drones = await _droneRepository.GetListAsync();
        return drones.Count == 1
            ? drones[0].Id
            : throw new UserFriendlyException(drones.Count == 0
                ? "Add the drone first: a flight log belongs to a drone."
                : "Choose the drone the log comes from.");
    }

    private async Task<FlightLogDto> MapAsync(FlightLog log, bool hasOriginal)
    {
        var flights = await AsyncExecuter.ToListAsync((await _flightRepository.GetQueryableAsync())
            .Where(f => f.FlightLogId == log.Id)
            .OrderBy(f => f.IndexInLog)
            .Select(f => new FlightLogFlightDto
            {
                Id = f.Id, Number = f.Number, IndexInLog = f.IndexInLog, Duration = f.Duration,
                MaxDistance = f.MaxDistance, OverallResult = f.OverallResult
            }));

        return new FlightLogDto
        {
            Id = log.Id,
            FileName = log.FileName,
            UploadedAt = log.UploadedAt,
            UploadedBy = await GetUserNameAsync(log.CreatorId),
            FileSize = log.FileSize,
            Checksum = log.Checksum,
            Status = log.Status,
            IsSynthetic = log.IsSynthetic,
            StatusMessage = log.StatusMessage,
            FirmwareVersion = log.FirmwareVersion,
            FramesLostPercent = log.FramesLostPercent,
            HasOriginal = hasOriginal,
            Flights = flights
        };
    }

    /// <summary>Deleted accounts keep showing as the uploader (soft delete).</summary>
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
}
