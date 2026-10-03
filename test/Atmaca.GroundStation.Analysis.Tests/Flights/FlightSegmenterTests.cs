using System.Linq;
using Shouldly;
using Xunit;

namespace Atmaca.GroundStation.Analysis.Flights;

public class FlightSegmenterTests
{
    private static NormalizedSample[] Armed(params int[] armed) =>
        armed.Select((a, i) => new NormalizedSample { Time = i * 0.1, Armed = a == 1 }).ToArray();

    [Fact]
    public void One_Flight_Per_Arming_Including_The_Disarm_Sample()
    {
        //                       0  1  2  3  4  5  6  7  8  9
        var samples = Armed(0, 1, 1, 0, 0, 0, 1, 1, 1, 0);

        FlightSegmenter.Split(samples).ShouldBe([new FlightSegment(1, 4), new FlightSegment(6, 10)]);
    }

    [Fact]
    public void A_Log_That_Ends_Armed_Ends_The_Flight_At_The_Last_Sample()
    {
        FlightSegmenter.Split(Armed(0, 1, 1)).ShouldBe([new FlightSegment(1, 3)]);
    }

    [Fact]
    public void Bench_Log_Without_Arming_Has_No_Flight()
    {
        FlightSegmenter.Split(Armed(0, 0, 0)).ShouldBeEmpty();
    }

    [Fact]
    public void Synthetic_Flight_Is_One_Flight_Over_The_Whole_File()
    {
        var samples = SampleFiles.Read("battery_rth");

        FlightSegmenter.Split(samples).ShouldBe([new FlightSegment(0, samples.Count)]);
    }
}
