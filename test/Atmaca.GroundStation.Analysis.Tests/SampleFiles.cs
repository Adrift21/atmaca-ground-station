using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Atmaca.GroundStation.Analysis.Parsing;

namespace Atmaca.GroundStation.Analysis;

/// <summary>The synthetic flights of samples/ (copied next to the test assembly).</summary>
public static class SampleFiles
{
    public static string PathOf(string fileName) => Path.Combine(AppContext.BaseDirectory, "samples", fileName);

    public static IReadOnlyList<NormalizedSample> Read(string name)
    {
        using var reader = new StreamReader(PathOf(name + ".csv"));
        return NormalizedCsvReader.Read(reader);
    }

    public static JsonElement Truth(string name) =>
        JsonDocument.Parse(File.ReadAllText(PathOf(name + ".truth.json"))).RootElement;
}
