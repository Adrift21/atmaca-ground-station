using System;
using System.Linq;
using Shouldly;
using Volo.Abp;
using Xunit;

namespace Atmaca.GroundStation.TestSessions;

public class TestSessionTests
{
    private static readonly DateTime Start = new(2026, 12, 5, 7, 0, 0, DateTimeKind.Utc);
    private static readonly Guid Flight1 = Guid.NewGuid();
    private static readonly Guid Flight2 = Guid.NewGuid();

    private static TestSession Planned(params (string? Criterion, string Text)[] objectives) =>
        new TestSession(Guid.NewGuid(), "Battery RTH #2", Start, "North field")
            .SetObjectives(objectives.Select(o => (Guid.NewGuid(), o.Criterion, o.Text)));

    private static Guid ObjectiveId(TestSession session, int position) =>
        session.Objectives.Single(o => o.Position == position).Id;

    [Fact]
    public void A_New_Session_Is_Planned()
    {
        var session = Planned(("SC-5", "Battery RTH at 200 m"));

        session.Status.ShouldBe(TestSessionStatus.Planned);
        session.Objectives.ShouldHaveSingleItem().Result.ShouldBe(TestObjectiveResult.Open);
        session.Objectives.Single().Label.ShouldBe("SC-5 Battery RTH at 200 m");
    }

    [Fact]
    public void Completing_Needs_Every_Objective_Marked()
    {
        var session = Planned(("SC-5", "Battery RTH at 200 m"), (null, "Check the charge with the charger"));
        session.MarkObjective(ObjectiveId(session, 0), TestObjectiveResult.Passed, Flight1, [Flight1]);

        var exception = Should.Throw<BusinessException>(session.Complete);
        exception.Code.ShouldBe(GroundStationDomainErrorCodes.TestSessionObjectivesOpen);
        exception.Data["Objectives"].ShouldBe("Check the charge with the charger");

        session.MarkObjective(ObjectiveId(session, 1), TestObjectiveResult.Failed, null, [Flight1]);
        session.Complete();
        session.Status.ShouldBe(TestSessionStatus.Completed);
    }

    [Fact]
    public void Only_A_Planned_Session_Can_Be_Completed_Or_Cancelled()
    {
        var session = Planned();
        session.Cancel("Wind 28 km/h, above the test limit.");

        session.Status.ShouldBe(TestSessionStatus.Cancelled);
        session.CancelReason.ShouldBe("Wind 28 km/h, above the test limit.");
        Should.Throw<BusinessException>(session.Complete).Code.ShouldBe(GroundStationDomainErrorCodes.TestSessionNotPlanned);
        Should.Throw<BusinessException>(() => session.Cancel("again")).Code.ShouldBe(GroundStationDomainErrorCodes.TestSessionNotPlanned);
    }

    [Fact]
    public void Cancelling_Needs_A_Reason()
    {
        Should.Throw<ArgumentException>(() => Planned().Cancel(" "));
    }

    [Fact]
    public void The_Evidence_Must_Be_A_Flight_Of_The_Session()
    {
        var session = Planned(("SC-5", "Battery RTH"));

        Should.Throw<BusinessException>(() =>
                session.MarkObjective(ObjectiveId(session, 0), TestObjectiveResult.Passed, Flight2, [Flight1]))
            .Code.ShouldBe(GroundStationDomainErrorCodes.TestSessionFlightNotLinked);
    }

    [Fact]
    public void An_Unlinked_Flight_Is_No_Longer_Evidence()
    {
        var session = Planned(("SC-5", "Battery RTH"));
        session.MarkObjective(ObjectiveId(session, 0), TestObjectiveResult.Passed, Flight1, [Flight1]);

        session.ForgetFlight(Flight1);

        var objective = session.Objectives.Single();
        objective.EvidenceFlightId.ShouldBeNull();
        objective.Result.ShouldBe(TestObjectiveResult.Passed);
    }

    [Fact]
    public void Editing_The_Objectives_Keeps_The_Results_Of_Unchanged_Ones()
    {
        var session = Planned(("SC-5", "Battery RTH"), (null, "Charger check"), (null, "Video"));
        var battery = ObjectiveId(session, 0);
        var charger = ObjectiveId(session, 1);
        session.MarkObjective(battery, TestObjectiveResult.Passed, null, []);
        session.MarkObjective(charger, TestObjectiveResult.Passed, null, []);

        session.SetObjectives([(charger, null, "Charger check after landing"), (battery, "SC-5", "Battery RTH"), (Guid.NewGuid(), null, "New task")]);

        session.Objectives.OrderBy(o => o.Position).Select(o => (o.Description, o.Result)).ShouldBe([
            ("Charger check after landing", TestObjectiveResult.Open),
            ("Battery RTH", TestObjectiveResult.Passed),
            ("New task", TestObjectiveResult.Open)
        ]);
    }

    [Fact]
    public void A_Completed_Session_Keeps_Its_Objectives_And_Allows_Corrections()
    {
        var session = Planned(("SC-5", "Battery RTH"), (null, "Charger check"));
        var battery = ObjectiveId(session, 0);
        var charger = ObjectiveId(session, 1);
        session.MarkObjective(battery, TestObjectiveResult.Passed, Flight1, [Flight1]);
        session.MarkObjective(charger, TestObjectiveResult.Passed, null, [Flight1]);
        session.Complete();

        // Saving the form unchanged (or with the same texts padded) is fine; any change to the list is not.
        session.SetObjectives([(battery, "SC-5", " Battery RTH "), (charger, null, "Charger check")]);
        var locked = Should.Throw<BusinessException>(() =>
            session.SetObjectives([(battery, "SC-5", "Battery RTH"), (charger, null, "Charger check"), (Guid.NewGuid(), null, "New")]));
        locked.Code.ShouldBe(GroundStationDomainErrorCodes.TestSessionObjectivesLocked);
        locked.Data["Status"].ShouldBe("completed");
        Should.Throw<BusinessException>(() => session.SetObjectives([(charger, null, "Charger check"), (battery, "SC-5", "Battery RTH")]))
            .Code.ShouldBe(GroundStationDomainErrorCodes.TestSessionObjectivesLocked);
        Should.Throw<BusinessException>(() => session.SetObjectives([(battery, "SC-5", "Battery RTH")]))
            .Code.ShouldBe(GroundStationDomainErrorCodes.TestSessionObjectivesLocked);

        session.MarkObjective(charger, TestObjectiveResult.Failed, Flight1, [Flight1]);
        session.Objectives.Single(o => o.Id == charger).Result.ShouldBe(TestObjectiveResult.Failed);
        Should.Throw<BusinessException>(() => session.MarkObjective(charger, TestObjectiveResult.Open, null, [Flight1]))
            .Code.ShouldBe(GroundStationDomainErrorCodes.TestSessionResultRequired);
    }

    [Fact]
    public void A_Cancelled_Session_Takes_No_Results()
    {
        var session = Planned(("SC-2", "Second hover"));
        session.Cancel("Wind 28 km/h");

        Should.Throw<BusinessException>(() => session.MarkObjective(ObjectiveId(session, 0), TestObjectiveResult.Passed, null, []))
            .Code.ShouldBe(GroundStationDomainErrorCodes.TestSessionCancelled);
        Should.Throw<BusinessException>(() => session.SetObjectives([]))
            .Code.ShouldBe(GroundStationDomainErrorCodes.TestSessionObjectivesLocked);
    }

    [Fact]
    public void Objectives_Name_Known_Success_Criteria()
    {
        Should.Throw<ArgumentException>(() => Planned(("SC-99", "Unknown")));
    }

    [Fact]
    public void Wind_Above_The_Test_Limit_Is_Flagged()
    {
        var session = Planned();
        session.SetConditions(15, 22, 10).IsWindAboveLimit.ShouldBeFalse("the limit is a mean wind of at most 15 km/h");
        session.SetConditions(16, 20, 10).IsWindAboveLimit.ShouldBeTrue();
        session.SetConditions(null, null, null).IsWindAboveLimit.ShouldBeFalse();
    }

    [Fact]
    public void Times_And_Checklist_Are_Consistent()
    {
        var session = Planned();

        Should.Throw<BusinessException>(() => session.SetTimes(Start, Start.AddHours(-1)))
            .Code.ShouldBe(GroundStationDomainErrorCodes.TestSessionTimes);
        Should.Throw<BusinessException>(() => session.SetChecklist(13, 12))
            .Code.ShouldBe(GroundStationDomainErrorCodes.TestSessionChecklist);
        Should.Throw<BusinessException>(() => session.SetChecklist(12, null));

        session.SetTimes(Start, Start.AddHours(1.5)).SetChecklist(11, 12);
        (session.ChecklistPassed, session.ChecklistTotal).ShouldBe((11, 12));
    }
}
