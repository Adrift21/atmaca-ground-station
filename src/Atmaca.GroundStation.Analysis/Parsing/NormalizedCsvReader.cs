using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Atmaca.GroundStation.Flights;

namespace Atmaca.GroundStation.Analysis.Parsing;

/// <summary>
/// Reads the normalized sample CSV written by tools/synthlog.py (and, later, by the INAV parser). The values are
/// plain (no quoting), so a comma split is sufficient. Columns may come in any order; extra columns are ignored.
/// </summary>
public static class NormalizedCsvReader
{
    /// <summary>Column names of tools/synthlog.py → COLUMNS.</summary>
    public static readonly IReadOnlyList<string> Columns =
    [
        "time_s", "armed", "lat", "lon", "alt_m", "ground_speed_ms", "vbat_v", "current_a", "mah_drawn",
        "flight_mode", "rth_reason", "failsafe", "rc_link_ok", "sticks_centered", "gps_sats"
    ];

    private static readonly Dictionary<string, FlightMode> Modes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["EASY"] = FlightMode.Easy,
        ["NORMAL"] = FlightMode.Normal,
        ["SPORT"] = FlightMode.Sport,
        ["RTH"] = FlightMode.Rth,
        ["LAND"] = FlightMode.Land
    };

    private static readonly Dictionary<string, RthReason> Reasons = new(StringComparer.OrdinalIgnoreCase)
    {
        [""] = RthReason.None,
        ["PILOT"] = RthReason.Pilot,
        ["FENCE"] = RthReason.Fence,
        ["BATTERY"] = RthReason.Battery,
        ["FAILSAFE"] = RthReason.Failsafe
    };

    /// <exception cref="LogFormatException">Missing column, unreadable value or time going backwards.</exception>
    public static IReadOnlyList<NormalizedSample> Read(TextReader reader)
    {
        var headerLine = reader.ReadLine();
        if (string.IsNullOrWhiteSpace(headerLine))
        {
            throw new LogFormatException("The file is empty.");
        }

        var header = headerLine.Split(',').Select(c => c.Trim()).ToList();
        var index = new Dictionary<string, int>();
        foreach (var column in Columns)
        {
            var position = header.FindIndex(h => string.Equals(h, column, StringComparison.OrdinalIgnoreCase));
            if (position < 0)
            {
                throw new LogFormatException(
                    $"Column '{column}' is missing. A normalized sample file needs the columns {string.Join(", ", Columns)}.");
            }

            index[column] = position;
        }

        var samples = new List<NormalizedSample>();
        var lineNumber = 1;
        string? line;
        while ((line = reader.ReadLine()) != null)
        {
            lineNumber++;
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            var fields = line.Split(',');
            if (fields.Length < header.Count)
            {
                throw new LogFormatException($"Line {lineNumber}: {fields.Length} values, expected {header.Count}.");
            }

            var row = new Row(fields, index, lineNumber);
            var sample = new NormalizedSample
            {
                Time = row.Double("time_s"),
                Armed = row.Bool("armed"),
                Latitude = row.Double("lat"),
                Longitude = row.Double("lon"),
                Altitude = row.Double("alt_m"),
                GroundSpeed = row.Double("ground_speed_ms"),
                Voltage = row.Double("vbat_v"),
                Current = row.Double("current_a"),
                MahDrawn = row.Double("mah_drawn"),
                FlightMode = Modes.GetValueOrDefault(row.Text("flight_mode"), FlightMode.Unknown),
                RthReason = row.Reason("rth_reason"),
                Failsafe = row.Bool("failsafe"),
                RcLinkOk = row.Bool("rc_link_ok"),
                SticksCentered = row.Bool("sticks_centered"),
                GpsSats = row.Int("gps_sats")
            };

            if (samples.Count > 0 && sample.Time < samples[^1].Time)
            {
                throw new LogFormatException(
                    $"Line {lineNumber}: time_s {sample.Time.ToString(CultureInfo.InvariantCulture)} is earlier than the previous sample.");
            }

            samples.Add(sample);
        }

        if (samples.Count == 0)
        {
            throw new LogFormatException("The file contains a header but no samples.");
        }

        return samples;
    }

    private readonly struct Row(string[] fields, Dictionary<string, int> index, int lineNumber)
    {
        public string Text(string column) => fields[index[column]].Trim();

        public double Double(string column)
        {
            var text = Text(column);
            return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && double.IsFinite(value)
                ? value
                : throw Invalid(column, text, "a number");
        }

        public int Int(string column)
        {
            var text = Text(column);
            return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
                ? value
                : throw Invalid(column, text, "a whole number");
        }

        public bool Bool(string column)
        {
            return Text(column) switch
            {
                "1" => true,
                "0" => false,
                var text when bool.TryParse(text, out var value) => value,
                var text => throw Invalid(column, text, "0 or 1")
            };
        }

        public RthReason Reason(string column)
        {
            var text = Text(column);
            return Reasons.TryGetValue(text, out var reason)
                ? reason
                : throw Invalid(column, text, "empty, PILOT, FENCE, BATTERY or FAILSAFE");
        }

        private LogFormatException Invalid(string column, string text, string expected) =>
            new($"Line {lineNumber}, column '{column}': '{text}' is not {expected}.");
    }
}
