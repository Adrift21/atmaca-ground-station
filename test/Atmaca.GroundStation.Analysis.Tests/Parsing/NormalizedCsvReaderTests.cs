using System.IO;
using System.Linq;
using Atmaca.GroundStation.Flights;
using Shouldly;
using Xunit;

namespace Atmaca.GroundStation.Analysis.Parsing;

public class NormalizedCsvReaderTests
{
    private const string Header =
        "time_s,armed,lat,lon,alt_m,ground_speed_ms,vbat_v,current_a,mah_drawn,flight_mode,rth_reason,failsafe,rc_link_ok,sticks_centered,gps_sats";

    private static LogFormatException Fails(string content) =>
        Should.Throw<LogFormatException>(() => NormalizedCsvReader.Read(new StringReader(content)));

    [Fact]
    public void Reads_A_Synthetic_Flight()
    {
        var samples = SampleFiles.Read("guest_fence");

        samples.Count.ShouldBe(File.ReadAllLines(SampleFiles.PathOf("guest_fence.csv")).Length - 1);
        var first = samples[0];
        first.Time.ShouldBe(0.1);
        first.Armed.ShouldBeTrue();
        first.Latitude.ShouldBe(41.17);
        first.Longitude.ShouldBe(29.6);
        first.FlightMode.ShouldBe(FlightMode.Easy);
        first.RthReason.ShouldBe(RthReason.None);
        first.GpsSats.ShouldBe(14);
        samples.ShouldContain(s => s.FlightMode == FlightMode.Rth && s.RthReason == RthReason.Fence);
        samples[^1].Armed.ShouldBeFalse();
    }

    [Fact]
    public void Columns_Can_Come_In_Any_Order()
    {
        var reordered = "gps_sats,time_s,armed,lat,lon,alt_m,ground_speed_ms,vbat_v,current_a,mah_drawn,flight_mode," +
                        "rth_reason,failsafe,rc_link_ok,sticks_centered,extra\n" +
                        "12,0.1,1,41.17,29.6,0.2,0,23.9,14,0.4,easy,,0,1,0,x\n";

        var sample = NormalizedCsvReader.Read(new StringReader(reordered)).Single();

        sample.GpsSats.ShouldBe(12);
        sample.FlightMode.ShouldBe(FlightMode.Easy);
    }

    [Fact]
    public void Missing_Column_Is_Named()
    {
        Fails(Header.Replace(",gps_sats", "") + "\n").Message.ShouldContain("'gps_sats' is missing");
    }

    [Fact]
    public void Wrong_Value_Names_Line_And_Column()
    {
        var exception = Fails(Header + "\n0.1,1,41.17,abc,0.2,0,23.9,14,0.4,EASY,,0,1,0,14\n");

        exception.Message.ShouldContain("Line 2");
        exception.Message.ShouldContain("'lon'");
    }

    [Fact]
    public void Unknown_Rth_Reason_Is_Rejected_But_Unknown_Mode_Is_Kept()
    {
        Fails(Header + "\n0.1,1,41.17,29.6,0.2,0,23.9,14,0.4,EASY,WIND,0,1,0,14\n").Message.ShouldContain("rth_reason");

        NormalizedCsvReader.Read(new StringReader(Header + "\n0.1,1,41.17,29.6,0.2,0,23.9,14,0.4,ACRO,,0,1,0,14\n"))
            .Single().FlightMode.ShouldBe(FlightMode.Unknown);
    }

    [Fact]
    public void Time_Must_Not_Go_Backwards()
    {
        Fails(Header + "\n0.2,1,41.17,29.6,0,0,24,14,0,EASY,,0,1,0,14\n0.1,1,41.17,29.6,0,0,24,14,0,EASY,,0,1,0,14\n")
            .Message.ShouldContain("Line 3");
    }

    [Fact]
    public void Empty_Files_Are_Rejected()
    {
        Fails("").Message.ShouldContain("empty");
        Fails(Header + "\n").Message.ShouldContain("no samples");
    }
}
