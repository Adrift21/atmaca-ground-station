namespace Atmaca.GroundStation.Analysis.Metrics;

/// <summary>The horizontal return leg of an RTH (UC-23 23.1).</summary>
/// <param name="Distance">Horizontal distance from home at the end of the climb [m].</param>
/// <param name="Charge">Charge used between the end of the climb and the start of the descent [mAh].</param>
public sealed record ReturnLegResult(double Distance, double Charge)
{
    /// <summary>Return cost k [mAh/m].</summary>
    public double Cost => Charge / Distance;
}
