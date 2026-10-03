using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Atmaca.GroundStation.Fleet;
using Atmaca.GroundStation.ParameterSets.Scripts;
using Atmaca.GroundStation.Permissions;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Content;
using Volo.Abp.Data;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;

namespace Atmaca.GroundStation.ParameterSets;

[Authorize(GroundStationPermissions.ParameterSets.Default)]
public class ConfigurationScriptAppService : GroundStationAppService, IConfigurationScriptAppService
{
    private readonly IRepository<ConfigurationScript, Guid> _scriptRepository;
    private readonly IRepository<SafetyParameterSet, Guid> _parameterSetRepository;
    private readonly IRepository<Drone, Guid> _droneRepository;
    private readonly IIdentityUserRepository _userRepository;
    private readonly ConfigurationScriptGenerator _generator;

    public ConfigurationScriptAppService(
        IRepository<ConfigurationScript, Guid> scriptRepository,
        IRepository<SafetyParameterSet, Guid> parameterSetRepository,
        IRepository<Drone, Guid> droneRepository,
        IIdentityUserRepository userRepository,
        ConfigurationScriptGenerator generator)
    {
        _scriptRepository = scriptRepository;
        _parameterSetRepository = parameterSetRepository;
        _droneRepository = droneRepository;
        _userRepository = userRepository;
        _generator = generator;
    }

    public async Task<ScriptOptionsDto> GetOptionsAsync(Guid setId)
    {
        var set = await _parameterSetRepository.GetAsync(setId);
        var scripts = await GetScriptsOfSetAsync(set.Name);
        List<Drone> drones;
        using (DataFilter.Disable<ISoftDelete>())
        {
            drones = await _droneRepository.GetListAsync();
        }

        return new ScriptOptionsDto
        {
            SetId = set.Id,
            SetName = set.Name,
            SetVersion = set.Version,
            SetType = set.Type,
            Violations = SafetyParameterSetValidator
                .Validate(set.Type, set.FenceRule, set.BatteryRthRule, set.ReturnSettings)
                .Select(v => new ParameterViolationDto { Field = v.Field, Message = v.Message })
                .ToList(),
            Templates = _generator.Templates.Select(t => new ScriptTemplateDto
            {
                Id = t.Id,
                FirmwareSeries = t.FirmwareSeries,
                DisplayName = t.DisplayName,
                MaxLogicConditions = t.MaxLogicConditions,
                SlotCount = t.LogicConditionCount(set.Type)
            }).ToList(),
            Drones = drones.Where(d => !d.IsDeleted).OrderBy(d => d.Name).Select(d => new ScriptDroneDto
            {
                Id = d.Id,
                Name = d.Name,
                FirmwareVersion = d.FirmwareVersion,
                TemplateId = _generator.FindTemplate(d.FirmwareVersion)?.Id
            }).ToList(),
            DefaultFirstSlot = scripts.Count == 0 ? 0 : scripts[0].Script.FirstLogicSlot,
            Scripts = scripts.Select(s => ToListItem(s.Script, s.Set, drones)).ToList()
        };
    }

    [Authorize(GroundStationPermissions.Scripts.Generate)]
    public async Task<ConfigurationScriptDto> GenerateAsync(Guid setId, GenerateConfigurationScriptDto input)
    {
        var set = await _parameterSetRepository.GetAsync(setId);
        var drone = await _droneRepository.GetAsync(input.DroneId);

        // Validates the set again and checks version and slots (UC-24 step 4, 24.0.E1, 24.0.E2).
        var generated = _generator.Generate(set, await GetUserNameAsync(set.CreatorId), input.FirmwareVersion,
            input.FirstSlot);

        // NFR-R9: the same set version, firmware and slot give the same text; it is recorded once.
        var existing = await _scriptRepository.FirstOrDefaultAsync(s =>
            s.SafetyParameterSetId == set.Id && s.DroneId == drone.Id && s.Hash == generated.Hash &&
            s.FirmwareVersion == generated.Template.FirmwareSeries && s.FirstLogicSlot == input.FirstSlot);
        if (existing != null)
        {
            return await ToDtoAsync(existing, set, generated, isNew: false);
        }

        var script = new ConfigurationScript(GuidGenerator.Create(), set.Id, drone.Id, generated.Template.FirmwareSeries,
            input.FirstSlot, generated.Text, generated.Hash, Clock.Now, CurrentUser.UserName);
        await _scriptRepository.InsertAsync(script, autoSave: true);
        return await ToDtoAsync(script, set, generated, isNew: true);
    }

    public async Task<ConfigurationScriptDto> GetAsync(Guid id)
    {
        var script = await _scriptRepository.GetAsync(id);
        var set = await _parameterSetRepository.GetAsync(script.SafetyParameterSetId);

        // Explanations are not stored: generation is deterministic, so they are produced again and used only if
        // the template still gives the recorded text.
        GeneratedScript? generated = null;
        try
        {
            var again = _generator.Generate(set, await GetUserNameAsync(set.CreatorId), script.FirmwareVersion,
                script.FirstLogicSlot);
            generated = again.Hash == script.Hash ? again : null;
        }
        catch (BusinessException)
        {
            // Template removed or rules changed since the script was recorded.
        }

        return await ToDtoAsync(script, set, generated, isNew: false);
    }

    public async Task<ScriptDiffDto?> GetDiffAsync(Guid id)
    {
        var script = await _scriptRepository.GetAsync(id);
        var set = await _parameterSetRepository.GetAsync(script.SafetyParameterSetId);
        var previous = await FindPreviousAsync(script, set);
        if (previous == null)
        {
            return null;
        }

        var lines = ScriptDiff.Compare(previous.Value.Script.Text, script.Text);
        return new ScriptDiffDto
        {
            PreviousScriptId = previous.Value.Script.Id,
            PreviousSetVersion = previous.Value.Set.Version,
            PreviousGeneratedAt = previous.Value.Script.GeneratedAt,
            Lines = lines.Select(l => new ScriptDiffLineDto
            {
                Kind = l.Kind switch { DiffKind.Added => "+", DiffKind.Removed => "-", _ => " " },
                Text = l.Text
            }).ToList(),
            Added = lines.Count(l => l.Kind == DiffKind.Added),
            Removed = lines.Count(l => l.Kind == DiffKind.Removed)
        };
    }

    public async Task<IRemoteStreamContent> GetFileAsync(Guid id)
    {
        var script = await _scriptRepository.GetAsync(id);
        var set = await _parameterSetRepository.GetAsync(script.SafetyParameterSetId);
        return new RemoteStreamContent(new MemoryStream(Encoding.ASCII.GetBytes(script.Text)), FileName(script, set),
            "text/plain");
    }

    /// <summary>"ATMACA_Guest-Picnic_v1_inav9.1_lc10.txt".</summary>
    public static string FileName(ConfigurationScript script, SafetyParameterSet set)
    {
        var name = Regex.Replace(InavCliWriter.ToAscii(set.Name), "[^A-Za-z0-9]+", "-").Trim('-');
        return $"ATMACA_{name}_v{set.Version}_inav{script.FirmwareVersion}_lc{script.FirstLogicSlot}.txt";
    }

    private async Task<ConfigurationScriptDto> ToDtoAsync(ConfigurationScript script, SafetyParameterSet set,
        GeneratedScript? generated, bool isNew)
    {
        var template = _generator.FindTemplate(script.FirmwareVersion);
        Drone? drone;
        using (DataFilter.Disable<ISoftDelete>())
        {
            drone = await _droneRepository.FindAsync(script.DroneId);
        }

        var slotCount = template?.LogicConditionCount(set.Type) ?? 0;
        var previous = await FindPreviousAsync(script, set);
        return new ConfigurationScriptDto
        {
            Id = script.Id,
            SetId = set.Id,
            SetName = set.Name,
            SetVersion = set.Version,
            SetType = set.Type,
            DroneName = drone?.Name ?? "-",
            Firmware = template?.DisplayName ?? "INAV " + script.FirmwareVersion,
            TemplateId = template?.Id,
            FirstSlot = script.FirstLogicSlot,
            LastSlot = script.FirstLogicSlot + slotCount - 1,
            SlotCount = slotCount,
            Text = script.Text,
            Hash = script.Hash,
            HashVerified = ConfigurationScriptGenerator.BodyHash(script.Text) == script.Hash,
            GeneratedAt = script.GeneratedAt,
            GeneratedBy = script.GeneratedBy,
            Explanations = generated?.Explanations
                .Select(e => new LogicExplanationDto { Slot = e.Slot, Text = e.Text })
                .ToList() ?? [],
            Notes = generated?.Notes.ToList() ?? [],
            IsNew = isNew,
            PreviousScriptId = previous?.Script.Id
        };
    }

    /// <summary>The script recorded before this one for any version of the set and the same drone.</summary>
    private async Task<(ConfigurationScript Script, SafetyParameterSet Set)?> FindPreviousAsync(
        ConfigurationScript script, SafetyParameterSet set)
    {
        var scripts = await GetScriptsOfSetAsync(set.Name);
        var index = scripts.FindIndex(s => s.Script.Id == script.Id);
        return scripts
            .Skip(index + 1)
            .Where(s => s.Script.DroneId == script.DroneId)
            .Select(s => ((ConfigurationScript, SafetyParameterSet)?)(s.Script, s.Set))
            .FirstOrDefault();
    }

    /// <summary>
    /// Scripts of all versions of a set, newest first in the order they were recorded (the demo scripts carry the
    /// generation times of the mock-ups but are recorded when the database is seeded; see LoadedParameterSetProvider).
    /// </summary>
    private async Task<List<(ConfigurationScript Script, SafetyParameterSet Set)>> GetScriptsOfSetAsync(string setName)
    {
        var query =
            from s in await _scriptRepository.GetQueryableAsync()
            join v in await _parameterSetRepository.GetQueryableAsync() on s.SafetyParameterSetId equals v.Id
            where v.Name == setName
            orderby s.CreationTime descending, s.GeneratedAt descending
            select new { Script = s, Set = v };
        return (await AsyncExecuter.ToListAsync(query)).Select(r => (r.Script, r.Set)).ToList();
    }

    private ConfigurationScriptListItemDto ToListItem(ConfigurationScript script, SafetyParameterSet set,
        IEnumerable<Drone> drones) => new()
    {
        Id = script.Id,
        SetId = set.Id,
        SetVersion = set.Version,
        DroneName = drones.FirstOrDefault(d => d.Id == script.DroneId)?.Name ?? "-",
        Firmware = _generator.FindTemplate(script.FirmwareVersion)?.DisplayName ?? "INAV " + script.FirmwareVersion,
        FirstSlot = script.FirstLogicSlot,
        Hash = script.Hash,
        GeneratedAt = script.GeneratedAt,
        GeneratedBy = script.GeneratedBy
    };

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
