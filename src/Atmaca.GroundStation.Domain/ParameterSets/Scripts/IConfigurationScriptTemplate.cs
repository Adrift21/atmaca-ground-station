using System.Collections.Generic;
using Atmaca.GroundStation.Pilots;

namespace Atmaca.GroundStation.ParameterSets.Scripts;

/// <param name="Slot">Logic-condition index on the flight controller.</param>
/// <param name="Text">What the condition does, in words (UC-24 step 5).</param>
public sealed record LogicExplanation(int Slot, string Text);

/// <param name="Lines">The script below the header, ending with <c>save</c>.</param>
/// <param name="Explanations">One entry per logic condition, in slot order.</param>
/// <param name="Notes">What the administrator must know about this mapping (limits of the firmware, assumptions).</param>
public sealed record ScriptBody(
    IReadOnlyList<string> Lines,
    IReadOnlyList<LogicExplanation> Explanations,
    IReadOnlyList<string> Notes);

/// <summary>
/// Maps a valid parameter set to the CLI commands of one INAV version (NFR-S2: one template per supported
/// version; supporting a new version means adding a template and its golden-file tests). A template must be
/// deterministic (NFR-R9) and use only setting names and logic-condition IDs verified in the sources of its
/// version (docs/inav-notes.md).
/// </summary>
public interface IConfigurationScriptTemplate
{
    /// <summary>Stable key, e.g. "inav-9.1".</summary>
    string Id { get; }

    /// <summary>Major.minor of the firmware, e.g. "9.1"; any patch release of it is accepted.</summary>
    string FirmwareSeries { get; }

    /// <summary>E.g. "INAV 9.1.x".</summary>
    string DisplayName { get; }

    /// <summary>Number of logic-condition slots of the firmware.</summary>
    int MaxLogicConditions { get; }

    int LogicConditionCount(PilotType setType);

    ScriptBody Build(SafetyParameterSet set, int firstSlot);
}
