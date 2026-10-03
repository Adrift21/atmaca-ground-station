using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp.DependencyInjection;

namespace Atmaca.GroundStation.Flights.Decoding;

/// <summary>
/// INAV blackbox logs as downloaded with the INAV Configurator (NFR-E1). Will run INAV's blackbox_decode as an
/// external process (GPL-3.0, never linked) and map its CSV to normalized samples in one mapping class.
/// <para>
/// Not integrated yet: the decoder's column names must be taken from a real decoded log (CLAUDE.md open item),
/// so nothing is guessed here. Such uploads are stored unchanged and end as Failed; they can be analysed again
/// as soon as this decoder works (UC-19 exception 19.0.E1).
/// </para>
/// </summary>
[ExposeServices(typeof(IFlightLogDecoder))]
public class BlackboxLogDecoder : IFlightLogDecoder, ITransientDependency
{
    public IReadOnlyCollection<string> Extensions { get; } = [".txt", ".bbl", ".bfl"];

    public Task<DecodedFlightLog> DecodeAsync(Stream content, string fileName, CancellationToken cancellationToken)
    {
        throw new DecoderUnavailableException(
            "INAV blackbox logs cannot be decoded yet: blackbox_decode is connected once a bench log has shown its " +
            "CSV columns.");
    }
}
