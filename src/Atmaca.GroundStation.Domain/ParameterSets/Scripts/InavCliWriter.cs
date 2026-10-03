using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Atmaca.GroundStation.ParameterSets.Scripts;

/// <summary>
/// Writes INAV CLI lines. The CLI reads at most 64 characters per line and drops everything outside printable
/// ASCII (src/main/fc/cli.c, cliBuffer[64]); a cut-off command would be applied half or rejected. So every line
/// is checked to be printable ASCII and at most <see cref="MaxLineLength"/> characters, and comments stand on
/// lines of their own (the CLI strips everything from '#').
/// </summary>
public sealed class InavCliWriter
{
    public const int MaxLineLength = 63;

    private readonly List<string> _lines = [];
    private readonly List<LogicExplanation> _explanations = [];
    private int _nextSlot;

    public InavCliWriter(int firstSlot)
    {
        FirstSlot = firstSlot;
        _nextSlot = firstSlot;
    }

    public int FirstSlot { get; }

    /// <summary>Slot of the next logic condition.</summary>
    public int NextSlot => _nextSlot;

    public IReadOnlyList<string> Lines => _lines;

    public IReadOnlyList<LogicExplanation> Explanations => _explanations;

    public void Comment(string text) => Add("# " + text);

    public void Section(string title) => Add("# --- " + title + " ---");

    public void Set(string name, string value) => Add($"set {name} = {value}");

    public void Set(string name, int value) => Set(name, value.ToString(CultureInfo.InvariantCulture));

    /// <summary>
    /// <c>logic &lt;slot&gt; &lt;enabled&gt; &lt;activator&gt; &lt;operation&gt; &lt;A type&gt; &lt;A value&gt;
    /// &lt;B type&gt; &lt;B value&gt; &lt;flags&gt;</c> (docs/Programming Framework.md), preceded by a short comment.
    /// </summary>
    /// <returns>The slot of the new logic condition.</returns>
    public int Logic(int activator, int operation, Operand a, Operand b, string comment, string explanation)
    {
        var slot = _nextSlot++;
        Comment($"LC {slot}: {comment}");
        // Invariant culture: some cultures write the minus sign of -1 as U+2212, which the CLI would drop.
        Add(string.Create(CultureInfo.InvariantCulture,
            $"logic {slot} 1 {activator} {operation} {a.Type} {a.Value} {b.Type} {b.Value} 0"));
        _explanations.Add(new LogicExplanation(slot, explanation));
        return slot;
    }

    public void Save() => Add("save");

    private void Add(string line)
    {
        if (line.Length > MaxLineLength)
        {
            throw new InvalidOperationException($"CLI line longer than {MaxLineLength} characters: {line}");
        }

        foreach (var c in line)
        {
            if (c < 32 || c > 126)
            {
                throw new InvalidOperationException($"CLI line with a character the INAV CLI drops: {line}");
            }
        }

        _lines.Add(line);
    }

    /// <summary>Printable ASCII for comments: Turkish letters and dashes are transliterated, the rest becomes '?'.</summary>
    public static string ToAscii(string text)
    {
        var builder = new StringBuilder(text.Length);
        foreach (var c in text.Normalize(NormalizationForm.FormD))
        {
            var mapped = c switch
            {
                'ı' => "i",
                'İ' => "I",
                '–' or '—' or '−' => "-",
                '‘' or '’' => "'",
                '“' or '”' => "\"",
                '·' => ".",
                _ when CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark => string.Empty,
                _ when c is >= ' ' and <= '~' => c.ToString(),
                _ => "?"
            };
            builder.Append(mapped);
        }

        return builder.ToString();
    }

    /// <summary>Shortens <paramref name="text"/> to <paramref name="maxLength"/> characters with "..." at the end.</summary>
    public static string Fit(string text, int maxLength) =>
        text.Length <= maxLength ? text : text[..(maxLength - 3)] + "...";
}

/// <param name="Type">Operand type (logicOperandType_e).</param>
/// <param name="Value">Value, channel number, flight parameter or LC index, depending on the type.</param>
public readonly record struct Operand(int Type, int Value);
