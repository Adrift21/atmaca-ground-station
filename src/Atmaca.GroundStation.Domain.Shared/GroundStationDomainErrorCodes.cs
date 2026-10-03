namespace Atmaca.GroundStation;

public static class GroundStationDomainErrorCodes
{
    /* Codes are mapped to texts in Localization/GroundStation/en.json ("GroundStation:..."). */

    public const string FlightLogInvalidStatusTransition = "GroundStation:FlightLog:InvalidStatusTransition";

    /// <summary>Figure 11: an upload is accepted only if its checksum is new.</summary>
    public const string FlightLogDuplicate = "GroundStation:FlightLog:Duplicate";

    public const string FlightLogUnsupportedFileType = "GroundStation:FlightLog:UnsupportedFileType";

    public const string FlightLogTooLarge = "GroundStation:FlightLog:TooLarge";

    public const string FlightLogEmpty = "GroundStation:FlightLog:Empty";

    public const string FlightLogOriginalMissing = "GroundStation:FlightLog:OriginalMissing";

    /// <summary>UC-16 exception 16.0.E2.</summary>
    public const string LastActiveAdministrator = "GroundStation:User:LastActiveAdministrator";

    public const string UnknownRole = "GroundStation:User:UnknownRole";

    public const string CannotDeleteOwnAccount = "GroundStation:User:CannotDeleteOwnAccount";

    /// <summary>UC-17 step 6: a guest must have a guest-type parameter set.</summary>
    public const string PilotGuestNeedsGuestSet = "GroundStation:Pilot:GuestNeedsGuestSet";

    /// <summary>NFR-R5: a guest must fly with the guest transmitter profile.</summary>
    public const string PilotGuestNeedsGuestProfile = "GroundStation:Pilot:GuestNeedsGuestProfile";

    public const string PilotErased = "GroundStation:Pilot:Erased";

    /// <summary>UC-23 exception 23.0.E1; the violated rules are in the data ("Violations").</summary>
    public const string ParameterSetInvalid = "GroundStation:ParameterSet:Invalid";

    /// <summary>UC-23 POST-1: earlier versions remain read-only.</summary>
    public const string ParameterSetNotLatest = "GroundStation:ParameterSet:NotLatest";

    public const string ParameterSetNameExists = "GroundStation:ParameterSet:NameExists";

    /// <summary>UC-24 exception 24.0.E1.</summary>
    public const string ScriptFirmwareUnsupported = "GroundStation:Script:FirmwareUnsupported";

    /// <summary>UC-24 exception 24.0.E2.</summary>
    public const string ScriptNotEnoughSlots = "GroundStation:Script:NotEnoughSlots";
}
