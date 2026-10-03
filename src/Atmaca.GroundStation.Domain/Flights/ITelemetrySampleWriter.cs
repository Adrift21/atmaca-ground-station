using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Atmaca.GroundStation.Flights;

/// <summary>
/// Inserts the telemetry of a flight in bulk, inside the current unit of work and its transaction (NFR-R8).
/// ABP's generic repository publishes an "entity created" event per entity and compares every new event with all
/// earlier ones, so 50,000 samples of a long log would take minutes (NFR-P5: 60 s); telemetry rows need no events.
/// </summary>
public interface ITelemetrySampleWriter
{
    /// <remarks>Pending changes of the unit of work (the new flight) are saved first, so the rows can refer to it.</remarks>
    Task InsertAsync(IReadOnlyCollection<TelemetrySample> samples, CancellationToken cancellationToken = default);
}
