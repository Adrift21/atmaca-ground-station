using System;
using Shouldly;
using Volo.Abp;
using Xunit;

namespace Atmaca.GroundStation.Flights;

/// <summary>State machine of RAD Figure 11.</summary>
public class FlightLogStatusTests
{
    private static FlightLog NewLog() =>
        new(Guid.NewGuid(), "LOG00001.TXT", new string('a', 64), 1024, "logs/LOG00001.TXT", DateTime.UtcNow, Guid.NewGuid());

    [Fact]
    public void New_Log_Is_Uploaded()
    {
        NewLog().Status.ShouldBe(FlightLogStatus.Uploaded);
    }

    [Fact]
    public void Analysis_Without_Warning_Ends_In_Analyzed()
    {
        var log = NewLog();

        log.StartDecoding();
        log.StartAnalysing("9.1.0", 0);
        log.CompleteAnalysis();

        log.Status.ShouldBe(FlightLogStatus.Analyzed);
        log.StatusMessage.ShouldBeNull();
        log.FirmwareVersion.ShouldBe("9.1.0");
    }

    [Fact]
    public void Analysis_With_Warning_Ends_In_AnalyzedWithWarnings()
    {
        var log = NewLog();

        log.StartDecoding();
        log.StartAnalysing("9.1.0", 3.4);
        log.CompleteAnalysis("3.4 % of the frames could not be decoded.");

        log.Status.ShouldBe(FlightLogStatus.AnalyzedWithWarnings);
        log.FramesLostPercent.ShouldBe(3.4);
        log.StatusMessage.ShouldNotBeNull();
    }

    [Fact]
    public void Decoder_Error_Ends_In_Failed_And_Keeps_Flights()
    {
        var log = NewLog();
        log.StartDecoding();
        log.StartAnalysing("9.1.0", 0);
        log.AddFlight(Guid.NewGuid(), 1, 1, Guid.NewGuid(), DateTime.UtcNow, new HomePoint(41.17, 29.6, 0));
        log.CompleteAnalysis();

        // Re-analysis after a decoder update fails: existing flights must stay (NFR-R8).
        log.StartDecoding();
        log.Fail("blackbox_decode timed out");

        log.Status.ShouldBe(FlightLogStatus.Failed);
        log.StatusMessage.ShouldBe("blackbox_decode timed out");
        log.Flights.Count.ShouldBe(1);
    }

    [Theory]
    [InlineData(FlightLogStatus.Failed)]
    [InlineData(FlightLogStatus.Analyzed)]
    [InlineData(FlightLogStatus.AnalyzedWithWarnings)]
    public void Reanalyse_Is_Allowed_From_Final_States(FlightLogStatus finalStatus)
    {
        var log = NewLog();
        log.StartDecoding();
        if (finalStatus == FlightLogStatus.Failed)
        {
            log.Fail("error");
        }
        else
        {
            log.StartAnalysing("9.1.0", 0);
            log.CompleteAnalysis(finalStatus == FlightLogStatus.AnalyzedWithWarnings ? "warning" : null);
        }

        log.StartDecoding();

        log.Status.ShouldBe(FlightLogStatus.Decoding);
        log.StatusMessage.ShouldBeNull();
    }

    [Fact]
    public void Cannot_Analyse_Before_Decoding()
    {
        var log = NewLog();

        var exception = Should.Throw<BusinessException>(() => log.StartAnalysing("9.1.0", 0));

        exception.Code.ShouldBe(GroundStationDomainErrorCodes.FlightLogInvalidStatusTransition);
    }

    [Fact]
    public void Cannot_Start_Decoding_Twice()
    {
        var log = NewLog();
        log.StartDecoding();

        Should.Throw<BusinessException>(() => log.StartDecoding());
    }

    [Fact]
    public void Uploaded_Log_Cannot_Fail_Or_Complete()
    {
        var log = NewLog();

        Should.Throw<BusinessException>(() => log.Fail("error"));
        Should.Throw<BusinessException>(() => log.CompleteAnalysis());
    }

    [Fact]
    public void Flights_Of_A_Synthetic_Log_Are_Synthetic()
    {
        var log = NewLog();
        log.StartDecoding();
        log.StartAnalysing(null, null, isSynthetic: true);

        log.IsSynthetic.ShouldBeTrue();
        log.AddFlight(Guid.NewGuid(), 1, 1, Guid.NewGuid(), DateTime.UtcNow, new HomePoint(41.17, 29.6, 0)).IsSynthetic.ShouldBeTrue();
    }

    [Fact]
    public void Flight_Index_Must_Be_Unique_Within_The_Log()
    {
        var log = NewLog();
        var home = new HomePoint(41.17, 29.6, 0);
        log.AddFlight(Guid.NewGuid(), 1, 1, Guid.NewGuid(), DateTime.UtcNow, home);

        Should.Throw<ArgumentException>(() =>
            log.AddFlight(Guid.NewGuid(), 2, 1, Guid.NewGuid(), DateTime.UtcNow, home));
    }

    [Fact]
    public void Checksum_Must_Be_A_Sha256_Hex_String()
    {
        Should.Throw<ArgumentException>(() =>
            new FlightLog(Guid.NewGuid(), "LOG00001.TXT", "abc", 1, "blob", DateTime.UtcNow, Guid.NewGuid()));
    }
}
