using System;

namespace Atmaca.GroundStation.Analysis;

/// <summary>
/// The content of a log cannot be read. The message is meant for the user (it names the line and column).
/// </summary>
public class LogFormatException : Exception
{
    public LogFormatException(string message)
        : base(message)
    {
    }
}
