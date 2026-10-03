using Volo.Abp.BlobStoring;

namespace Atmaca.GroundStation.Flights;

/// <summary>
/// BLOB container of the original log files, stored unchanged (NFR-R8). File system provider, base path from
/// the setting "GroundStation:BlobStorage:BasePath" (see GroundStationDomainModule).
/// </summary>
[BlobContainerName("flight-logs")]
public class FlightLogContainer
{
}
