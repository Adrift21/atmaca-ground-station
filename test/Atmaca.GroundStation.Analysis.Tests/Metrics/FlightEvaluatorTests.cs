using System.Linq;
using Atmaca.GroundStation.Flights;
using Atmaca.GroundStation.Metrics;
using Shouldly;
using Xunit;

namespace Atmaca.GroundStation.Analysis.Metrics;

public class FlightEvaluatorTests
{
    private static readonly BatterySettings Battery = new(3000, 0.2, 150, 0.9, 5.0);
    private static readonly FenceSettings GuestFence = new(50, 30, 1.0, Mandatory: true);
    private static readonly FenceSettings OwnerFence = new(50, 30, 1.0, Mandatory: false);

    private static FlightEvaluation Evaluate(string name, EvaluationSettings settings) =>
        FlightEvaluator.Evaluate(new FlightTrack(SampleFiles.Read(name)), settings);

    private static MetricResult Metric(FlightEvaluation evaluation, MetricDefinition definition) =>
        evaluation.Metrics.Single(m => m.Definition == definition);

    private static string[] MetricNames(FlightEvaluation evaluation) =>
        evaluation.Metrics.Select(m => m.Definition.Name).ToArray();

    [Fact]
    public void Guest_Flight_With_Fence_Breach_And_Release()
    {
        var evaluation = Evaluate("guest_fence", new EvaluationSettings(GuestFence, Battery));

        evaluation.Events.Select(e => (e.Type, e.Time)).ShouldBe([
            (FlightEventType.Arm, 0.1), (FlightEventType.FenceBreach, 18.8), (FlightEventType.RthStart, 19.6),
            (FlightEventType.FenceRelease, 28.1), (FlightEventType.Landing, 43.7), (FlightEventType.Disarm, 52.8)
        ]);
        evaluation.Events.Single(e => e.Type == FlightEventType.RthStart).Reason.ShouldBe("FENCE");
        evaluation.Events.Single(e => e.Type == FlightEventType.FenceBreach).Reason.ShouldEndWith("from home, R = 50 m");

        MetricNames(evaluation).ShouldBe([
            MetricDefinitions.FenceResponse.Name, MetricDefinitions.FenceOvershootHorizontal.Name,
            MetricDefinitions.FenceOvershootVertical.Name, MetricDefinitions.RemainingCapacity.Name,
            MetricDefinitions.ChargeUsed.Name
        ]);
        Metric(evaluation, MetricDefinitions.FenceResponse).ShouldBe(
            new MetricResult(MetricDefinitions.FenceResponse, Metric(evaluation, MetricDefinitions.FenceResponse).Value, 1.0, true));
        Metric(evaluation, MetricDefinitions.FenceResponse).Value.ShouldBe(0.8, 1e-9);
        Metric(evaluation, MetricDefinitions.FenceOvershootHorizontal).Value.ShouldBe(10.7, 0.01);
        Metric(evaluation, MetricDefinitions.RemainingCapacity).Value.ShouldBe((3000 - 209.9) / 30, 1e-9);
        Metric(evaluation, MetricDefinitions.ChargeUsed).Value.ShouldBe(209.5, 1e-9);
        evaluation.Findings.ShouldBeEmpty();
        evaluation.OverallResult(incompleteData: false).ShouldBe(FlightResult.Pass);
    }

    [Fact]
    public void Fence_Rth_Without_Parameter_Set_Is_A_Warning()
    {
        var evaluation = Evaluate("guest_fence", EvaluationSettings.None);

        evaluation.Events.ShouldNotContain(e => e.Type == FlightEventType.FenceBreach);
        MetricNames(evaluation).ShouldBe([MetricDefinitions.ChargeUsed.Name]);
        evaluation.Findings.ShouldHaveSingleItem().ShouldBe(new EvaluationFinding(FindingSeverity.Warning,
            "A fence RTH started at 19.5 s, but the flight has no safety parameter set, so the fence response " +
            "(SC-6) was not evaluated."));
        evaluation.OverallResult(false).ShouldBe(FlightResult.Warnings);
    }

    [Fact]
    public void Fence_Rth_Without_Breach_Of_The_Sets_Radius_Is_A_Warning()
    {
        var evaluation = Evaluate("guest_fence", new EvaluationSettings(GuestFence with { Radius = 100 }));

        evaluation.Findings.ShouldHaveSingleItem().Message.ShouldStartWith(
            "A fence RTH started at 19.5 s, but the track shows no breach of R = 100 m confirmed for 1.0 s");
        evaluation.OverallResult(false).ShouldBe(FlightResult.Warnings);
    }

    [Fact]
    public void Breach_Of_A_Mandatory_Fence_Without_Fence_Rth_Fails()
    {
        var evaluation = Evaluate("battery_rth", new EvaluationSettings(GuestFence, Battery));

        evaluation.Events.ShouldContain(e => e.Type == FlightEventType.FenceBreach && e.Time == 16.6);
        evaluation.Findings.ShouldContain(new EvaluationFinding(FindingSeverity.Failure,
            "The fence breach confirmed at 16.5 s was not followed by a fence RTH."));
        MetricNames(evaluation).ShouldNotContain(MetricDefinitions.FenceResponse.Name);
        Metric(evaluation, MetricDefinitions.FenceOvershootHorizontal).Passed.ShouldBe(false);
        evaluation.OverallResult(false).ShouldBe(FlightResult.Fail);
    }

    [Fact]
    public void Owner_Fence_Without_Fence_Rth_Is_Not_Evaluated()
    {
        // The pilot may fly an owner set with the fence switched off.
        var evaluation = Evaluate("battery_rth", new EvaluationSettings(OwnerFence, Battery));

        evaluation.Events.ShouldNotContain(e => e.Type == FlightEventType.FenceBreach);
        MetricNames(evaluation).ShouldNotContain(n => n.StartsWith("Fence"));
        evaluation.Findings.ShouldBeEmpty();
    }

    [Fact]
    public void Battery_Rth_Flight()
    {
        var evaluation = Evaluate("battery_rth", new EvaluationSettings(Battery: Battery));

        evaluation.Events.Select(e => (e.Type, e.Time, e.Reason)).ShouldBe([
            (FlightEventType.Arm, 0.1, null), (FlightEventType.RthStart, 306.7, "BATTERY"),
            (FlightEventType.Disarm, 368.5, null)
        ]);
        MetricNames(evaluation).ShouldBe([
            MetricDefinitions.BatteryThresholdError.Name, MetricDefinitions.RemainingCapacity.Name,
            MetricDefinitions.LandingError.Name, MetricDefinitions.ReturnCost.Name, MetricDefinitions.ReturnDistance.Name,
            MetricDefinitions.ReturnCharge.Name, MetricDefinitions.ChargeUsed.Name
        ]);
        Metric(evaluation, MetricDefinitions.BatteryThresholdError).Value.ShouldBe(13.795689397158185, 1e-9);
        Metric(evaluation, MetricDefinitions.RemainingCapacity).Value.ShouldBe(613.1 / 30, 1e-9);
        Metric(evaluation, MetricDefinitions.LandingError).Value.ShouldBe(2.0017755103228247, 1e-9);
        Metric(evaluation, MetricDefinitions.ReturnCost).ShouldBe(
            new MetricResult(MetricDefinitions.ReturnCost, 0.9011413003709046, null, null));
        var distance = Metric(evaluation, MetricDefinitions.ReturnDistance).Value;
        var charge = Metric(evaluation, MetricDefinitions.ReturnCharge).Value;
        (charge / distance).ShouldBe(0.9011413003709046, 1e-12);
        distance.ShouldBeGreaterThan(250);
        evaluation.Metrics.Where(m => m.Passed != null).ShouldAllBe(m => m.Passed == true);
        evaluation.OverallResult(false).ShouldBe(FlightResult.Pass);
    }

    [Fact]
    public void Remaining_Capacity_Uses_The_Battery_Flown()
    {
        var evaluation = Evaluate("battery_rth", new EvaluationSettings(Battery: Battery, PackCapacity: 2500));

        var remaining = Metric(evaluation, MetricDefinitions.RemainingCapacity);
        remaining.Value.ShouldBe((2500 - 2386.9) / 25, 1e-9);
        remaining.Passed.ShouldBe(false);
        evaluation.OverallResult(false).ShouldBe(FlightResult.Fail);
    }

    [Fact]
    public void Battery_Rth_Without_Parameter_Set_Is_A_Warning()
    {
        var evaluation = Evaluate("battery_rth", EvaluationSettings.None);

        MetricNames(evaluation).ShouldBe([
            MetricDefinitions.LandingError.Name, MetricDefinitions.ReturnCost.Name, MetricDefinitions.ReturnDistance.Name,
            MetricDefinitions.ReturnCharge.Name, MetricDefinitions.ChargeUsed.Name
        ]);
        evaluation.Findings.ShouldHaveSingleItem().Message.ShouldContain("battery threshold (SC-5) was not evaluated");
        evaluation.OverallResult(false).ShouldBe(FlightResult.Warnings);
    }

    [Fact]
    public void Failsafe_Flight_Ends_With_The_Pilot_Taking_Over()
    {
        var evaluation = Evaluate("failsafe_rth", EvaluationSettings.None);

        evaluation.Events.Select(e => (e.Type, e.Time, e.Reason)).ShouldBe([
            (FlightEventType.Arm, 0.1, null), (FlightEventType.LinkLost, 35.1, null),
            (FlightEventType.RthStart, 35.6, "FAILSAFE"), (FlightEventType.Failsafe, 35.6, null),
            (FlightEventType.Override, 57.9, "NORMAL"), (FlightEventType.Disarm, 98.3, null)
        ]);
        MetricNames(evaluation).ShouldBe([MetricDefinitions.FailsafeResponse.Name, MetricDefinitions.ChargeUsed.Name]);
        Metric(evaluation, MetricDefinitions.FailsafeResponse).Value.ShouldBe(0.5, 1e-9);
        evaluation.OverallResult(false).ShouldBe(FlightResult.Pass);
    }

    [Theory]
    [InlineData("hover_before_tuning", FlightResult.Fail)]
    [InlineData("hover_after_tuning", FlightResult.Pass)]
    public void Hover_Flight(string name, FlightResult expected)
    {
        var evaluation = Evaluate(name, EvaluationSettings.None);

        MetricNames(evaluation).ShouldBe([
            MetricDefinitions.HoverDriftRms.Name, MetricDefinitions.HoverDriftMax.Name,
            MetricDefinitions.AltitudeHoldRms.Name, MetricDefinitions.HoverSegmentDuration.Name,
            MetricDefinitions.ChargeUsed.Name
        ]);
        Metric(evaluation, MetricDefinitions.HoverSegmentDuration).Value.ShouldBe(60.9, 1e-9);
        evaluation.Events.Select(e => e.Type).ShouldBe([
            FlightEventType.Arm, FlightEventType.ModeChange, FlightEventType.Landing, FlightEventType.Disarm
        ]);
        evaluation.OverallResult(false).ShouldBe(expected);
    }

    [Fact]
    public void The_Longest_Hover_Is_Evaluated()
    {
        var track = new TrackBuilder()
            .Then(250, s => s with { SticksCentered = true })
            .Then(5, s => TrackBuilder.North(s with { SticksCentered = false }, 1))
            .Then(300, s => s with { SticksCentered = true })
            .Build();

        var evaluation = FlightEvaluator.Evaluate(track, EvaluationSettings.None);

        Metric(evaluation, MetricDefinitions.HoverSegmentDuration).Value.ShouldBe(29.9, 1e-9);
    }

    [Fact]
    public void Rth_Followed_By_Land_Is_An_Rth_Landing()
    {
        var track = new TrackBuilder()
            .Then(100, s => TrackBuilder.North(s, 1))
            .Then(s => s with { FlightMode = FlightMode.Rth, RthReason = RthReason.Pilot })
            .Then(98, s => TrackBuilder.North(s, -1))
            .Then(5, s => s with { FlightMode = FlightMode.Land })
            .Then(s => s with { Armed = false })
            .Build();

        var evaluation = FlightEvaluator.Evaluate(track, EvaluationSettings.None);

        Metric(evaluation, MetricDefinitions.LandingError).Value.ShouldBe(2.0, 1e-6);
        evaluation.Events.Select(e => e.Type).ShouldBe([
            FlightEventType.Arm, FlightEventType.RthStart, FlightEventType.Landing, FlightEventType.Disarm
        ]);
    }

    [Fact]
    public void Leaving_A_Pilot_Rth_Is_A_Mode_Change()
    {
        var track = new TrackBuilder()
            .Then(s => s with { FlightMode = FlightMode.Rth })
            .Then(s => s with { FlightMode = FlightMode.Normal })
            .Build();

        FlightEvaluator.Evaluate(track, EvaluationSettings.None).Events
            .Select(e => (e.Type, e.Reason))
            .ShouldBe([(FlightEventType.Arm, null), (FlightEventType.RthStart, "PILOT"), (FlightEventType.ModeChange, "NORMAL")]);
    }

    [Fact]
    public void Flight_Without_Criteria_Is_Not_Evaluated()
    {
        var evaluation = FlightEvaluator.Evaluate(new TrackBuilder().Then(10, s => s).Build(), EvaluationSettings.None);

        MetricNames(evaluation).ShouldBe([MetricDefinitions.ChargeUsed.Name]);
        evaluation.OverallResult(false).ShouldBe(FlightResult.NotEvaluated);
        evaluation.OverallResult(incompleteData: true).ShouldBe(FlightResult.Warnings);
    }

    [Fact]
    public void Lost_Frames_Turn_A_Pass_Into_Warnings_But_Not_A_Fail()
    {
        Evaluate("hover_after_tuning", EvaluationSettings.None).OverallResult(true).ShouldBe(FlightResult.Warnings);
        Evaluate("hover_before_tuning", EvaluationSettings.None).OverallResult(true).ShouldBe(FlightResult.Fail);
    }
}
