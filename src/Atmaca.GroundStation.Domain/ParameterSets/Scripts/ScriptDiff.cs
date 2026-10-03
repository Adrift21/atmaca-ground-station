using System.Collections.Generic;

namespace Atmaca.GroundStation.ParameterSets.Scripts;

public enum DiffKind
{
    Same,
    Added,
    Removed
}

public sealed record DiffLine(DiffKind Kind, string Text);

/// <summary>Line differences between two scripts (UC-24 alternative 24.1), by longest common subsequence.</summary>
public static class ScriptDiff
{
    public static IReadOnlyList<DiffLine> Compare(string oldText, string newText)
    {
        var a = oldText.TrimEnd('\n').Split('\n');
        var b = newText.TrimEnd('\n').Split('\n');

        // lcs[i, j] = length of the common subsequence of a[i..] and b[j..]
        var lcs = new int[a.Length + 1, b.Length + 1];
        for (var i = a.Length - 1; i >= 0; i--)
        {
            for (var j = b.Length - 1; j >= 0; j--)
            {
                lcs[i, j] = a[i] == b[j] ? lcs[i + 1, j + 1] + 1 : System.Math.Max(lcs[i + 1, j], lcs[i, j + 1]);
            }
        }

        var result = new List<DiffLine>();
        int x = 0, y = 0;
        while (x < a.Length && y < b.Length)
        {
            if (a[x] == b[y])
            {
                result.Add(new DiffLine(DiffKind.Same, a[x]));
                x++;
                y++;
            }
            else if (lcs[x + 1, y] >= lcs[x, y + 1])
            {
                result.Add(new DiffLine(DiffKind.Removed, a[x++]));
            }
            else
            {
                result.Add(new DiffLine(DiffKind.Added, b[y++]));
            }
        }

        while (x < a.Length)
        {
            result.Add(new DiffLine(DiffKind.Removed, a[x++]));
        }

        while (y < b.Length)
        {
            result.Add(new DiffLine(DiffKind.Added, b[y++]));
        }

        return result;
    }
}
