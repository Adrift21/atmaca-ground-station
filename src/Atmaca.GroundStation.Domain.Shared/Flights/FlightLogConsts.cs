namespace Atmaca.GroundStation.Flights;

public static class FlightLogConsts
{
    public const int MaxFileNameLength = 256;
    public const int MaxBlobNameLength = 256;

    /// <summary>SHA-256 as lower-case hex (NFR-R8).</summary>
    public const int ChecksumLength = 64;

    public const int MaxFirmwareVersionLength = 32;
    public const int MaxStatusMessageLength = 1024;

    public const int MaxNotesLength = FlightConsts.MaxNotesLength;

    /// <summary>64 MB, a 10-minute log (NFR-P5, upload mock-up).</summary>
    public const long MaxFileSize = 64L * 1024 * 1024;
}
