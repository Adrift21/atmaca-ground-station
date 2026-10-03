namespace Atmaca.GroundStation.ParameterSets.Scripts;

/// <summary>
/// IDs of the INAV 9.1 Programming Framework used by <see cref="Inav91ScriptTemplate"/>, taken from
/// src/main/programming/logic_condition.h at tag 9.1.0 (the documentation table numbers the operand types
/// differently; the source is authoritative). Do not reuse for another version without checking its sources.
/// </summary>
internal static class Inav91
{
    public const int MaxLogicConditions = 64; // MAX_LOGIC_CONDITIONS

    /// <summary>Activator value meaning "always active".</summary>
    public const int Always = -1;

    // logicOperation_e
    public const int GreaterThan = 2;
    public const int LowerThan = 3;
    public const int Low = 4;   // RC value < 1333
    public const int High = 6;  // RC value > 1666
    public const int And = 7;
    public const int Or = 8;
    public const int Not = 12;
    public const int Sticky = 13; // A sets, B resets; A wins
    public const int Add = 14;
    public const int Multiply = 16;
    public const int Divide = 17;
    public const int OverrideRcChannel = 38; // A = channel (1-based), B = value [us]; read by rxGetChannelValue()
    public const int Delay = 48; // true once A has been true for B ms

    // logicOperandType_e
    private const int TypeValue = 0;
    private const int TypeRcChannel = 1;
    private const int TypeFlight = 2;
    private const int TypeLogicCondition = 4;

    // logicFlightOperands_e
    private const int FlightHomeDistance = 1;       // m
    private const int FlightCellVoltage = 5;        // 0.01 V (getBatteryAverageCellVoltage; the header comment "V / 10" is wrong); 0 without cell count
    private const int FlightMahDrawn = 7;           // mAh
    private const int FlightAltitude = 12;          // cm above home
    private const int FlightIsArmed = 17;           // 1 while armed
    private const int FlightIsAltitudeControl = 19; // 1 while the navigation holds the altitude (ALTHOLD, POSHOLD, RTH …)
    private const int FlightIsFailsafe = 24;        // 1 while the failsafe phase is not idle (failsafePhase() != FAILSAFE_IDLE)

    public static Operand Value(int value) => new(TypeValue, value);

    public static Operand Rc(int channel) => new(TypeRcChannel, channel);

    public static Operand Lc(int slot) => new(TypeLogicCondition, slot);

    public static readonly Operand HomeDistance = new(TypeFlight, FlightHomeDistance);

    public static readonly Operand CellVoltage = new(TypeFlight, FlightCellVoltage);

    public static readonly Operand MahDrawn = new(TypeFlight, FlightMahDrawn);

    public static readonly Operand Altitude = new(TypeFlight, FlightAltitude);

    public static readonly Operand IsAltitudeControl = new(TypeFlight, FlightIsAltitudeControl);

    public static readonly Operand IsFailsafe = new(TypeFlight, FlightIsFailsafe);

    public static readonly Operand IsArmed = new(TypeFlight, FlightIsArmed);

    public static readonly Operand None = Value(0);
}
