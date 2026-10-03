using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Atmaca.GroundStation.Pilots;

namespace Atmaca.GroundStation.ParameterSets;

/// <summary>What the "Generate script" form needs (UC-24 step 2).</summary>
public class ScriptOptionsDto
{
    public Guid SetId { get; set; }

    public string SetName { get; set; } = null!;

    public int SetVersion { get; set; }

    public PilotType SetType { get; set; }

    /// <summary>Validated again before generation (RAD Figure 7); empty when valid.</summary>
    public List<ParameterViolationDto> Violations { get; set; } = [];

    /// <summary>Supported INAV versions, newest first (24.0.E1).</summary>
    public List<ScriptTemplateDto> Templates { get; set; } = [];

    public List<ScriptDroneDto> Drones { get; set; } = [];

    /// <summary>First slot of the last script for this set, otherwise 0.</summary>
    public int DefaultFirstSlot { get; set; }

    /// <summary>Scripts generated for any version of the set, newest first.</summary>
    public List<ConfigurationScriptListItemDto> Scripts { get; set; } = [];
}

public class ScriptTemplateDto
{
    public string Id { get; set; } = null!;

    /// <summary>E.g. "9.1"; the value to send as <see cref="GenerateConfigurationScriptDto.FirmwareVersion"/>.</summary>
    public string FirmwareSeries { get; set; } = null!;

    public string DisplayName { get; set; } = null!;

    public int MaxLogicConditions { get; set; }

    /// <summary>Logic conditions this set needs with this template.</summary>
    public int SlotCount { get; set; }
}

public class ScriptDroneDto
{
    public Guid Id { get; set; }

    public string Name { get; set; } = null!;

    /// <summary>As recorded for the drone, e.g. "9.1.0".</summary>
    public string? FirmwareVersion { get; set; }

    /// <summary>Template matching the recorded firmware, if any.</summary>
    public string? TemplateId { get; set; }
}

public class GenerateConfigurationScriptDto
{
    public Guid DroneId { get; set; }

    /// <summary>INAV version, e.g. "9.1" or "9.1.0".</summary>
    [Required]
    [StringLength(ConfigurationScriptConsts.MaxFirmwareVersionLength)]
    public string FirmwareVersion { get; set; } = null!;

    /// <summary>First free logic-condition slot on the flight controller.</summary>
    [Range(0, 255)]
    public int FirstSlot { get; set; }
}

public class ConfigurationScriptListItemDto
{
    public Guid Id { get; set; }

    public Guid SetId { get; set; }

    public int SetVersion { get; set; }

    public string DroneName { get; set; } = null!;

    /// <summary>E.g. "INAV 9.1.x".</summary>
    public string Firmware { get; set; } = null!;

    public int FirstSlot { get; set; }

    public string Hash { get; set; } = null!;

    /// <summary>UTC.</summary>
    public DateTime GeneratedAt { get; set; }

    public string? GeneratedBy { get; set; }
}

public class ConfigurationScriptDto : ConfigurationScriptListItemDto
{
    public string SetName { get; set; } = null!;

    public PilotType SetType { get; set; }

    public string? TemplateId { get; set; }

    public int LastSlot { get; set; }

    public int SlotCount { get; set; }

    public string Text { get; set; } = null!;

    /// <summary>The body still matches the hash in its header.</summary>
    public bool HashVerified { get; set; }

    /// <summary>One entry per logic condition (UC-24 step 5); empty if the template has changed since.</summary>
    public List<LogicExplanationDto> Explanations { get; set; } = [];

    public List<string> Notes { get; set; } = [];

    /// <summary>The script was generated now (false: an identical script had been recorded before).</summary>
    public bool IsNew { get; set; }

    /// <summary>The previous script of the set for the same drone (UC-24 24.1).</summary>
    public Guid? PreviousScriptId { get; set; }
}

public class LogicExplanationDto
{
    public int Slot { get; set; }

    public string Text { get; set; } = null!;
}

public class ScriptDiffDto
{
    public Guid PreviousScriptId { get; set; }

    public int PreviousSetVersion { get; set; }

    /// <summary>UTC.</summary>
    public DateTime PreviousGeneratedAt { get; set; }

    public List<ScriptDiffLineDto> Lines { get; set; } = [];

    public int Added { get; set; }

    public int Removed { get; set; }
}

public class ScriptDiffLineDto
{
    /// <summary>" " unchanged, "+" added, "-" removed.</summary>
    public string Kind { get; set; } = null!;

    public string Text { get; set; } = null!;
}
