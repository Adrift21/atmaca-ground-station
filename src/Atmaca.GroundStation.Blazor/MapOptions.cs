namespace Atmaca.GroundStation.Blazor;

/// <summary>
/// Tile provider of the flight map (NFR-E3: OpenStreetMap over HTTPS with attribution, provider configurable).
/// Section <c>GroundStation:Map</c>; e.g. a self-hosted tile server for the field.
/// </summary>
public class MapOptions
{
    public const string SectionName = "GroundStation:Map";

    /// <summary>Leaflet URL template with {z}, {x}, {y} (and optionally {s}).</summary>
    public string TileUrl { get; set; } = "https://tile.openstreetmap.org/{z}/{x}/{y}.png";

    /// <summary>HTML shown in the map corner; OpenStreetMap requires "© OpenStreetMap contributors".</summary>
    public string Attribution { get; set; } =
        "&copy; <a href=\"https://www.openstreetmap.org/copyright\">OpenStreetMap</a> contributors";

    public int MaxZoom { get; set; } = 19;
}
