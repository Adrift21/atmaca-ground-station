using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Volo.Abp.DependencyInjection;

namespace Atmaca.GroundStation.Flights.Decoding;

public class FlightLogDecoderSelector : ITransientDependency
{
    private readonly IReadOnlyList<IFlightLogDecoder> _decoders;

    public FlightLogDecoderSelector(IEnumerable<IFlightLogDecoder> decoders)
    {
        _decoders = decoders.ToList();
    }

    /// <summary>All accepted extensions, e.g. ".csv, .txt, .bbl, .bfl".</summary>
    public IReadOnlyList<string> Extensions => _decoders.SelectMany(d => d.Extensions).Distinct().ToList();

    public IFlightLogDecoder? Find(string fileName)
    {
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        return _decoders.FirstOrDefault(d => d.Extensions.Contains(extension, StringComparer.Ordinal));
    }
}
