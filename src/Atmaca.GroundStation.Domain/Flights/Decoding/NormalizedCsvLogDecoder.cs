using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Atmaca.GroundStation.Analysis.Parsing;
using Volo.Abp.DependencyInjection;

namespace Atmaca.GroundStation.Flights.Decoding;

/// <summary>
/// Imports a file that is already in the normalized sample format (samples/*.csv). Used for the synthetic flights
/// until real INAV logs exist; such files carry no firmware version and no absolute start time.
/// Registered explicitly: ABP's naming convention only exposes interfaces that match the class name.
/// </summary>
[ExposeServices(typeof(IFlightLogDecoder))]
public class NormalizedCsvLogDecoder : IFlightLogDecoder, ITransientDependency
{
    public IReadOnlyCollection<string> Extensions { get; } = [".csv"];

    public Task<DecodedFlightLog> DecodeAsync(Stream content, string fileName, CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(content, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
        var samples = NormalizedCsvReader.Read(reader);
        return Task.FromResult(new DecodedFlightLog(samples, FirmwareVersion: null, LogStartTime: null, FramesLostPercent: null,
            IsSynthetic: true));
    }
}
