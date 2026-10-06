using System;
using System.Collections.Generic;
using System.Linq;
using Atmaca.GroundStation.Metrics;
using Atmaca.GroundStation.TestSessions;
using Shouldly;
using Xunit;

namespace Atmaca.GroundStation.SuccessCriteria;

public class SuccessCriterionEvaluatorTests
{
    private static readonly DateTime Day = new(2026, 11, 1, 10, 0, 0, DateTimeKind.Utc);

    private static FlightEvidence Flight(int number, params (string Name, double Value, bool? Passed)[] metrics) =>
        new(number, Day.AddDays(number), TimeSpan.FromMinutes(6),
            metrics.ToDictionary(m => m.Name, m => new MetricEvidence(m.Value, m.Passed)), null, null, false, false);

    private static CriterionStatus Status(string id, IEnumerable<FlightEvidence>? flights = null,
        IEnumerable<LogEvidence>? logs = null, IEnumerable<AssessmentEvidence>? assessments = null,
        bool includeSynthetic = false) =>
        SuccessCriterionEvaluator.Evaluate(flights ?? [], logs ?? [], assessments ?? [], includeSynthetic)
            .Single(c => c.Criterion.Id == id);

    [Fact]
    public void Every_Tracked_Criterion_Is_Reported_In_Order()
    {
        SuccessCriterionEvaluator.Evaluate([], [], []).Select(c => (c.Criterion.Id, c.State)).ShouldBe(
            SuccessCriteriaCatalog.All.Select(c => (c.Id, CriterionState.Open)));
        SuccessCriteriaCatalog.All.Count(c => c.Mandatory).ShouldBe(10);
    }

    [Fact]
    public void SC_2_Uses_The_Latest_Hover_Of_At_Least_60_Seconds()
    {
        var short22 = Flight(22, (MetricNames.HoverSegmentDuration, 58, null), (MetricNames.HoverDriftRms, 3.0, false),
            (MetricNames.HoverDriftMax, 5, false), (MetricNames.AltitudeHoldRms, 0.5, true));
        var long21 = Flight(21, (MetricNames.HoverSegmentDuration, 61, null), (MetricNames.HoverDriftRms, 1.2, true),
            (MetricNames.HoverDriftMax, 2.4, true), (MetricNames.AltitudeHoldRms, 0.4, true));

        var status = Status("SC-2", [short22, long21]);

        status.State.ShouldBe(CriterionState.Pass);
        status.Summary.ShouldBe("1.2 m RMS · 2.4 m max · altitude 0.4 m RMS (#21)");
        status.EvidenceFlightNumber.ShouldBe(21);
    }

    [Fact]
    public void SC_2_Fails_When_The_Latest_Hover_Drifts()
    {
        var hover = Flight(30, (MetricNames.HoverSegmentDuration, 60.9, null), (MetricNames.HoverDriftRms, 1.9, false),
            (MetricNames.HoverDriftMax, 3.98, false), (MetricNames.AltitudeHoldRms, 0.18, true));

        Status("SC-2", [hover]).State.ShouldBe(CriterionState.Fail);
    }

    [Fact]
    public void SC_6_Needs_Five_Breaches_And_Fails_At_The_First_Failed_One()
    {
        FlightEvidence Breach(int number, bool passed, bool released = true) =>
            Flight(number, (MetricNames.FenceResponse, passed ? 0.7 : 1.4, passed), (MetricNames.FenceOvershootHorizontal, 9.8, true),
                (MetricNames.FenceOvershootVertical, 1.0, true)) with { HasFenceRelease = released };

        var two = Status("SC-6", [Breach(1, true), Breach(2, true)]);
        two.State.ShouldBe(CriterionState.Open);
        two.Summary.ShouldBe("2/2 so far, 5 needed · last: response 0.7 s, overshoot 9.8 / 1.0 m (#2)");

        Status("SC-6", Enumerable.Range(1, 5).Select(n => Breach(n, true))).State.ShouldBe(CriterionState.Pass);
        Status("SC-6", [Breach(1, true), Breach(2, false)]).State.ShouldBe(CriterionState.Fail);
        Status("SC-6", [Breach(1, true, released: false)]).State.ShouldBe(CriterionState.Fail, "control must be returned");
    }

    [Fact]
    public void SC_3_Allows_One_Miss_In_Five_Trials_Started_At_100_m()
    {
        FlightEvidence Rth(int number, double landingError, double startDistance = 120) =>
            Flight(number, (MetricNames.LandingError, landingError, landingError <= 3)) with { PilotRthStartDistance = startDistance };

        Status("SC-3", [Rth(1, 1.0), Rth(2, 4.0), Rth(3, 2.0), Rth(4, 1.5), Rth(5, 2.5)]).State.ShouldBe(CriterionState.Pass);
        Status("SC-3", [Rth(1, 4.0), Rth(2, 4.0)]).State.ShouldBe(CriterionState.Fail);
        Status("SC-3", [Rth(1, 1.0, startDistance: 60)]).Trials.ShouldBe(0, "started closer than 100 m");
        Status("SC-3", [Flight(1, (MetricNames.LandingError, 1.0, true))]).Trials.ShouldBe(0, "no RTH started by the pilot");
    }

    [Fact]
    public void Only_The_Latest_Trials_Count()
    {
        // An old failed failsafe trial is outside the window of the latest 3.
        FlightEvidence Failsafe(int number, bool passed) =>
            Flight(number, (MetricNames.FailsafeResponse, passed ? 0.5 : 2.5, passed)) with { LinkLossDistance = 80 };

        var status = Status("SC-4", [Failsafe(1, false), Failsafe(2, true), Failsafe(3, true), Failsafe(4, true)]);

        status.State.ShouldBe(CriterionState.Pass);
        status.Summary.ShouldBe("3/3 in last 3 · 3 of 4 overall · last: response 0.5 s (#4)");
        (status.Trials, status.PassedTrials, status.TotalTrials, status.TotalPassed).ShouldBe((3, 3, 4, 3));
    }

    [Fact]
    public void Trial_Criteria_Show_The_Window_And_All_Trials()
    {
        // SC-3: 4 of the latest 5 must pass; 7 trials so far, the two oldest outside the window.
        FlightEvidence Rth(int number, bool passed) =>
            Flight(number, (MetricNames.LandingError, passed ? 1.8 : 4.0, passed)) with { PilotRthStartDistance = 120 };

        var status = Status("SC-3", [Rth(1, true), Rth(2, false), Rth(3, true), Rth(4, true), Rth(5, false), Rth(6, true), Rth(7, true)]);

        status.State.ShouldBe(CriterionState.Pass);
        status.Summary.ShouldBe("4/5 in last 5 · 5 of 7 overall · last: 1.8 m from take-off (#7)");
        Status("SC-3").Summary.ShouldBe("No trials yet (5 needed)");
    }

    [Fact]
    public void SC_4_Fails_When_The_Failsafe_Landing_Is_Far_From_Home()
    {
        var far = Flight(1, (MetricNames.FailsafeResponse, 0.5, true), (MetricNames.LandingError, 6.0, false))
            with { LinkLossDistance = 80 };

        Status("SC-4", [far]).State.ShouldBe(CriterionState.Fail);
    }

    [Fact]
    public void SC_4_Counts_Link_Losses_At_Least_50_m_From_Home()
    {
        var close = Flight(1, (MetricNames.FailsafeResponse, 0.5, true)) with { LinkLossDistance = 30 };
        var unknown = Flight(2, (MetricNames.FailsafeResponse, 0.5, true));

        Status("SC-4", [close, unknown]).Trials.ShouldBe(0);
        Status("SC-4", [close with { LinkLossDistance = 50 }]).Trials.ShouldBe(1);
    }

    [Fact]
    public void SC_5_Needs_The_Remaining_Charge_As_Well()
    {
        var withCharge = Flight(1, (MetricNames.BatteryThresholdError, 13.1, true), (MetricNames.RemainingCapacity, 20.4, true));
        var withoutCharge = Flight(2, (MetricNames.BatteryThresholdError, 13.1, true));

        var status = Status("SC-5", [withCharge]);
        status.State.ShouldBe(CriterionState.Open);
        status.Summary.ShouldBe("1/1 so far, 3 needed · last: error 13 mAh, 20 % left (#1)");
        Status("SC-5", [withoutCharge]).PassedTrials.ShouldBe(0);
    }

    [Fact]
    public void SC_8_Needs_Ten_Minutes_In_Easy_Mode()
    {
        var easy = Flight(1, (MetricNames.RemainingCapacity, 21, true)) with { Duration = new TimeSpan(0, 11, 40) };
        var sport = easy with { Number = 2, StartTime = easy.StartTime.AddDays(1), LeftEasyMode = true };
        var shortFlight = easy with { Number = 3, StartTime = easy.StartTime.AddDays(2), Duration = TimeSpan.FromMinutes(9) };

        var status = Status("SC-8", [easy, sport, shortFlight]);

        status.State.ShouldBe(CriterionState.Pass);
        status.Summary.ShouldBe("11 min 40 s, 21 % left (#1)");
    }

    [Fact]
    public void SC_9_Times_The_Analysis_Of_A_Ten_Minute_Log()
    {
        var shortLog = new LogEvidence("guest_fence.csv", Day.AddDays(2), TimeSpan.FromMinutes(1), TimeSpan.FromSeconds(0.4));
        var longLog = new LogEvidence("LOG00012.TXT", Day, TimeSpan.FromMinutes(10.2), TimeSpan.FromSeconds(4.2));
        var slowLog = new LogEvidence("LOG00013.TXT", Day.AddDays(3), TimeSpan.FromMinutes(12), TimeSpan.FromSeconds(75));

        var status = Status("SC-9", logs: [shortLog, longLog]);
        status.State.ShouldBe(CriterionState.Pass);
        status.Summary.ShouldBe("10.2 min log analysed in 4.2 s (LOG00012.TXT)");
        Status("SC-9", logs: [longLog, slowLog]).State.ShouldBe(CriterionState.Fail);
        Status("SC-9", logs: [shortLog]).Summary.ShouldBe("No 10-minute blackbox log analysed yet");
    }

    [Fact]
    public void SC_9_Counts_Only_Decoded_Blackbox_Logs()
    {
        // A normalized CSV import decodes nothing, so it never shows the analysis time of SC-9, not even in DEMO mode.
        var csv = new LogEvidence("long_hover.csv", Day, TimeSpan.FromMinutes(12), TimeSpan.FromSeconds(1.2), IsSynthetic: true);

        foreach (var includeSynthetic in new[] { false, true })
        {
            var status = Status("SC-9", logs: [csv], includeSynthetic: includeSynthetic);
            (status.State, status.Summary).ShouldBe((CriterionState.Open, "Not yet tested"));
        }
    }

    [Fact]
    public void Synthetic_Flights_And_Demo_Sessions_Count_Only_When_Included()
    {
        var hover = Flight(1, (MetricNames.HoverSegmentDuration, 61, null), (MetricNames.HoverDriftRms, 1.2, true),
            (MetricNames.HoverDriftMax, 2.4, true), (MetricNames.AltitudeHoldRms, 0.4, true)) with { IsSynthetic = true };
        var demo = new AssessmentEvidence("SC-7", TestObjectiveResult.Passed, Day, Guid.NewGuid(), "Guest flights", IsSynthetic: true);

        Status("SC-2", [hover]).State.ShouldBe(CriterionState.Open);
        Status("SC-7", assessments: [demo]).State.ShouldBe(CriterionState.Open);
        Status("SC-2", [hover], includeSynthetic: true).State.ShouldBe(CriterionState.Pass);
        Status("SC-7", assessments: [demo], includeSynthetic: true).State.ShouldBe(CriterionState.Pass);

        // A real flight counts in both modes.
        Status("SC-2", [hover with { IsSynthetic = false }]).State.ShouldBe(CriterionState.Pass);
    }

    [Fact]
    public void Assessed_Criteria_Follow_The_Latest_Completed_Session()
    {
        var earlier = new AssessmentEvidence("SC-7", TestObjectiveResult.Failed, Day, Guid.NewGuid(), "Bench test");
        var later = new AssessmentEvidence("SC-7", TestObjectiveResult.Passed, Day.AddDays(1), Guid.NewGuid(), "Guest flights");
        var open = new AssessmentEvidence("SC-7", TestObjectiveResult.Open, Day.AddDays(2), Guid.NewGuid(), "Later");

        var status = Status("SC-7", assessments: [earlier, later, open]);

        status.State.ShouldBe(CriterionState.Pass);
        status.Summary.ShouldBe("Passed in Guest flights");
        status.EvidenceSessionId.ShouldBe(later.SessionId);
        Status("SC-1").Summary.ShouldBe("Not assessed in a completed session yet");
    }
}
