using System;
using System.Globalization;

namespace Atmaca.GroundStation.Blazor.Components.Shared;

/// <summary>Display formats of the mock-ups ("28 Nov 2026 14:32", "7:05", "3 h 12 min", "51 m").</summary>
public static class GsFormat
{
    private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

    public static string Date(DateTime value) => value.ToString("d MMM yyyy", Culture);

    public static string DateTime(DateTime value) => value.ToString("d MMM yyyy HH:mm", Culture);

    /// <summary>Flight duration as minutes:seconds.</summary>
    public static string Duration(TimeSpan value) => $"{(int)value.TotalMinutes}:{value.Seconds:00}";

    /// <summary>Accumulated time such as the total flight time.</summary>
    public static string TotalDuration(TimeSpan value) =>
        value.TotalHours >= 1
            ? $"{(int)value.TotalHours} h {value.Minutes} min"
            : $"{(int)value.TotalMinutes} min";

    public static string Metres(double value) => value.ToString("0", Culture) + " m";
}
