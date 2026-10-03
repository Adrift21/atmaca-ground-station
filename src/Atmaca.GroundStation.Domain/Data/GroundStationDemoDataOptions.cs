namespace Atmaca.GroundStation.Data;

/// <summary>
/// Controls the illustrative data of the mock-ups (pilots, sets, sessions, flights).
/// Configuration: <c>"GroundStation": { "DemoData": { "IsEnabled": false } }</c>
/// or the environment variable <c>GroundStation__DemoData__IsEnabled=false</c>.
/// </summary>
public class GroundStationDemoDataOptions
{
    public const string ConfigurationSection = "GroundStation:DemoData";

    public bool IsEnabled { get; set; } = true;
}
