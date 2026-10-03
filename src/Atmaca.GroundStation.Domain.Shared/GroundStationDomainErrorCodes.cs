namespace Atmaca.GroundStation;

public static class GroundStationDomainErrorCodes
{
    /* Codes are mapped to texts in Localization/GroundStation/en.json ("GroundStation:..."). */

    public const string FlightLogInvalidStatusTransition = "GroundStation:FlightLog:InvalidStatusTransition";

    /// <summary>UC-16 exception 16.0.E2.</summary>
    public const string LastActiveAdministrator = "GroundStation:User:LastActiveAdministrator";

    public const string UnknownRole = "GroundStation:User:UnknownRole";

    public const string CannotDeleteOwnAccount = "GroundStation:User:CannotDeleteOwnAccount";

    /// <summary>UC-17 step 6: a guest must have a guest-type parameter set.</summary>
    public const string PilotGuestNeedsGuestSet = "GroundStation:Pilot:GuestNeedsGuestSet";

    /// <summary>NFR-R5: a guest must fly with the guest transmitter profile.</summary>
    public const string PilotGuestNeedsGuestProfile = "GroundStation:Pilot:GuestNeedsGuestProfile";

    public const string PilotErased = "GroundStation:Pilot:Erased";
}
