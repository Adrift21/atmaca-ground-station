using System.Collections.Generic;

namespace Atmaca.GroundStation.Flights;

public class FlightFilterOptionsDto
{
    public List<LookupDto> Pilots { get; set; } = [];

    public List<LookupDto> TestSessions { get; set; } = [];
}
