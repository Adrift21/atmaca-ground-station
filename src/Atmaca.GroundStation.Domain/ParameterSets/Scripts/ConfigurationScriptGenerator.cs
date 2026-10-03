using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Volo.Abp;
using Volo.Abp.DependencyInjection;

namespace Atmaca.GroundStation.ParameterSets.Scripts;

/// <param name="Text">Header and body, LF line endings, ending with "save" and a line feed.</param>
/// <param name="Hash">SHA-256 of the body (the lines below the header), lower-case hex; printed in the header.</param>
public sealed record GeneratedScript(
    string Text,
    string Hash,
    IConfigurationScriptTemplate Template,
    int FirstSlot,
    int SlotCount,
    IReadOnlyList<LogicExplanation> Explanations,
    IReadOnlyList<string> Notes)
{
    public int LastSlot => FirstSlot + SlotCount - 1;
}

/// <summary>
/// UC-24: validates the set again, selects the template of the firmware version and adds the header. The same
/// set version, template and first slot always give byte-identical text (NFR-R9): the header names who saved the
/// set version and when, not who generated the script; the generation itself is recorded in the database.
/// </summary>
public class ConfigurationScriptGenerator : ITransientDependency
{
    private static readonly Regex VersionPattern = new(@"(\d+)\.(\d+)", RegexOptions.CultureInvariant);

    public ConfigurationScriptGenerator(IEnumerable<IConfigurationScriptTemplate> templates)
    {
        Templates = templates.OrderByDescending(t => Version.Parse(t.FirmwareSeries)).ToList();
    }

    /// <summary>Newest firmware first.</summary>
    public IReadOnlyList<IConfigurationScriptTemplate> Templates { get; }

    /// <summary>"9.1", "9.1.0" and "INAV 9.1.x" all select the 9.1 template.</summary>
    public IConfigurationScriptTemplate? FindTemplate(string? firmwareVersion)
    {
        var match = VersionPattern.Match(firmwareVersion ?? string.Empty);
        if (!match.Success)
        {
            return null;
        }

        var series = $"{int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture)}." +
                     $"{int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture)}";
        return Templates.FirstOrDefault(t => t.FirmwareSeries == series);
    }

    /// <param name="setAuthor">User name of the creator of this set version, printed in the header.</param>
    public GeneratedScript Generate(SafetyParameterSet set, string? setAuthor, string firmwareVersion, int firstSlot)
    {
        var template = FindTemplate(firmwareVersion)
                       ?? throw new BusinessException(GroundStationDomainErrorCodes.ScriptFirmwareUnsupported)
                           .WithData("Version", firmwareVersion)
                           .WithData("Supported", string.Join(", ", Templates.Select(t => t.DisplayName)));

        SafetyParameterSetManager.EnsureValid(set.Type, set.FenceRule, set.BatteryRthRule, set.ReturnSettings);

        var count = template.LogicConditionCount(set.Type);
        if (firstSlot < 0 || firstSlot + count > template.MaxLogicConditions)
        {
            throw new BusinessException(GroundStationDomainErrorCodes.ScriptNotEnoughSlots)
                .WithData("Required", count)
                .WithData("FirstSlot", firstSlot)
                .WithData("LastAllowed", template.MaxLogicConditions - count)
                .WithData("Max", template.MaxLogicConditions)
                .WithData("Firmware", template.DisplayName);
        }

        var body = template.Build(set, firstSlot);
        var bodyText = string.Join('\n', body.Lines) + "\n";
        var hash = Sha256(bodyText);

        var header = new List<string>
        {
            "# ATMACA configuration script - paste into the INAV CLI",
            "# " + InavCliWriter.Fit(
                $"Set: {InavCliWriter.ToAscii(set.Name)}, v{set.Version}, {set.Type.ToString().ToLowerInvariant()}",
                InavCliWriter.MaxLineLength - 2),
            "# " + InavCliWriter.Fit(
                string.Create(CultureInfo.InvariantCulture,
                    $"Set saved: {set.CreationTime:yyyy-MM-dd HH:mm} UTC by {InavCliWriter.ToAscii(setAuthor ?? "-")}"),
                InavCliWriter.MaxLineLength - 2),
            $"# Target: {template.DisplayName} (template {template.Id})",
            string.Create(CultureInfo.InvariantCulture,
                $"# Logic conditions {firstSlot}-{firstSlot + count - 1} ({count} slots)"),
            "# SHA-256 of the lines below this header:",
            "# " + hash[..32],
            "# " + hash[32..],
            "#"
        };

        var text = string.Join('\n', header) + "\n" + bodyText;
        return new GeneratedScript(text, hash, template, firstSlot, count, body.Explanations, body.Notes);
    }

    /// <summary>The body hash of a stored script text (to check it against its header).</summary>
    public static string BodyHash(string text)
    {
        var lines = text.Split('\n');
        var headerEnd = Array.IndexOf(lines, "#");
        return Sha256(string.Join('\n', lines.Skip(headerEnd + 1)));
    }

    private static string Sha256(string text) =>
        Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(text))).ToLowerInvariant();
}
