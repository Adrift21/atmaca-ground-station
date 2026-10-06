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

    /// <summary>"Forgot password?" while no SMTP server is set up (Settings › Emailing).</summary>
    public const string PasswordResetByEmailUnavailable = "GroundStation:User:PasswordResetByEmailUnavailable";

    /// <summary>The SMTP server did not accept the password reset e-mail (details in the log).</summary>
    public const string PasswordResetEmailFailed = "GroundStation:User:PasswordResetEmailFailed";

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

    /// <summary>Completing or cancelling is only possible for a planned session (UC-22).</summary>
    public const string TestSessionNotPlanned = "GroundStation:TestSession:NotPlanned";

    /// <summary>UC-22 step 8: every objective is marked before the session is completed.</summary>
    public const string TestSessionObjectivesOpen = "GroundStation:TestSession:ObjectivesOpen";

    /// <summary>The evidence of an objective must be a flight of the session.</summary>
    public const string TestSessionFlightNotLinked = "GroundStation:TestSession:FlightNotLinked";

    public const string TestSessionTimes = "GroundStation:TestSession:Times";

    public const string TestSessionCancelled = "GroundStation:TestSession:Cancelled";

    /// <summary>The objectives of a completed or cancelled session are fixed; only their results can be corrected.</summary>
    public const string TestSessionObjectivesLocked = "GroundStation:TestSession:ObjectivesLocked";

    /// <summary>A result of a completed session can be corrected, but not reset to open.</summary>
    public const string TestSessionResultRequired = "GroundStation:TestSession:ResultRequired";

    public const string TestSessionChecklist = "GroundStation:TestSession:Checklist";
}
