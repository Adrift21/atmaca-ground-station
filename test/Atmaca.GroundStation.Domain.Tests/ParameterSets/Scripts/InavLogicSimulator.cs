using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Atmaca.GroundStation.ParameterSets.Scripts;

/// <summary>
/// Evaluates the "logic" lines of a script like INAV 9.1 does (src/main/programming/logic_condition.c,
/// logicConditionUpdateTask and logicConditionProcess): every cycle all slots in index order; a slot whose
/// activator is false gets the value 0; RC overrides are cleared at the start of each cycle. Implements the
/// operations used by the templates only. Lets the tests fly the fence and battery scenarios of UC-11 to UC-13.
/// </summary>
public sealed class InavLogicSimulator
{
    private sealed record Condition(int Slot, int Activator, int Operation, int TypeA, int ValueA, int TypeB, int ValueB);

    private readonly Dictionary<int, Condition> _conditions;
    private readonly int[] _value = new int[64];
    private readonly long[] _timeout = new long[64];
    private readonly bool[] _timeoutSatisfied = new bool[64];

    public InavLogicSimulator(string script)
    {
        _conditions = script.Split('\n')
            .Where(line => line.StartsWith("logic ", StringComparison.Ordinal))
            .Select(line => line.Split(' ').Skip(1).Select(v => int.Parse(v, CultureInfo.InvariantCulture)).ToArray())
            .Select(a => new Condition(a[0], a[2], a[3], a[4], a[5], a[6], a[7]))
            .ToDictionary(c => c.Slot);
    }

    public long TimeMs { get; private set; }

    /// <summary>Metres from home.</summary>
    public int HomeDistance { get; set; }

    /// <summary>Centimetres above home.</summary>
    public int Altitude { get; set; }

    public int MahDrawn { get; set; }

    /// <summary>Average cell voltage in 0.01 V (0 = not measured).</summary>
    public int CellVoltage { get; set; } = 390;

    /// <summary>The navigation holds the altitude (Easy, RTH …).</summary>
    public bool AltitudeControl { get; set; } = true;

    /// <summary>The failsafe phase is not idle (RC link lost, failsafe RTH or landing until the pilot takes over).</summary>
    public bool Failsafe { get; set; }

    public bool Armed { get; set; } = true;

    /// <summary>Raw RC channel values by 1-based channel number (default 1500).</summary>
    public Dictionary<int, int> Channels { get; } = new();

    /// <summary>Overrides set in the last cycle, by 1-based channel number.</summary>
    public Dictionary<int, int> Overrides { get; } = new();

    public int ValueOf(int slot) => _value[slot];

    /// <summary>Runs cycles of <paramref name="cycleMs"/> for <paramref name="durationMs"/>.</summary>
    public void Run(long durationMs, int cycleMs = 20)
    {
        for (long t = 0; t < durationMs; t += cycleMs)
        {
            TimeMs += cycleMs;
            Cycle();
        }
    }

    /// <summary>Disarm or arm: logicConditionReset().</summary>
    public void Reset()
    {
        Array.Clear(_value);
        Array.Clear(_timeout);
        Array.Clear(_timeoutSatisfied);
    }

    private void Cycle()
    {
        Overrides.Clear();
        for (var slot = 0; slot < 64; slot++)
        {
            if (!_conditions.TryGetValue(slot, out var c))
            {
                continue;
            }

            var active = c.Activator == -1 || _value[c.Activator] != 0;
            _value[slot] = active ? Compute(c) : 0;
        }
    }

    private int Compute(Condition c)
    {
        var a = Operand(c.TypeA, c.ValueA);
        var b = Operand(c.TypeB, c.ValueB);
        switch (c.Operation)
        {
            case 2: return a > b ? 1 : 0;
            case 3: return a < b ? 1 : 0;
            case 4: return a < 1333 ? 1 : 0;
            case 6: return a > 1666 ? 1 : 0;
            case 7: return a != 0 && b != 0 ? 1 : 0;
            case 8: return a != 0 || b != 0 ? 1 : 0;
            case 12: return a == 0 ? 1 : 0;
            case 13: return a != 0 ? 1 : b != 0 ? 0 : _value[c.Slot];
            case 14: return a + b;
            case 16: return a * b;
            case 17: return b != 0 ? a / b : a;
            case 38:
                Overrides[a] = Math.Clamp(b, 750, 2250);
                return 1;
            case 48:
                if (a != 0)
                {
                    if (_timeout[c.Slot] == 0)
                    {
                        _timeout[c.Slot] = TimeMs + b;
                    }
                    else if (TimeMs > _timeout[c.Slot])
                    {
                        _timeoutSatisfied[c.Slot] = true;
                        return 1;
                    }
                    else if (_timeoutSatisfied[c.Slot])
                    {
                        return 1;
                    }
                }
                else
                {
                    _timeout[c.Slot] = 0;
                    _timeoutSatisfied[c.Slot] = false;
                }

                return 0;
            default:
                throw new NotSupportedException($"Operation {c.Operation} is not simulated.");
        }
    }

    private int Operand(int type, int value) => type switch
    {
        0 => value,
        1 => Channels.GetValueOrDefault(value, 1500),
        2 => value switch
        {
            1 => HomeDistance,
            5 => CellVoltage,
            7 => MahDrawn,
            12 => Altitude,
            17 => Armed ? 1 : 0,
            19 => AltitudeControl ? 1 : 0,
            24 => Failsafe ? 1 : 0,
            _ => throw new NotSupportedException($"Flight operand {value} is not simulated.")
        },
        4 => _value[value],
        _ => throw new NotSupportedException($"Operand type {type} is not simulated.")
    };
}
