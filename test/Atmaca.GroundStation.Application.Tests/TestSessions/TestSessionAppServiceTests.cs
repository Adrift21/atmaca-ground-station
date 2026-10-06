using System;
using System.Linq;
using System.Threading.Tasks;
using Atmaca.GroundStation.Dashboard;
using Atmaca.GroundStation.SuccessCriteria;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Modularity;
using Xunit;

namespace Atmaca.GroundStation.TestSessions;

/// <summary>UC-22 and the success criteria of the dashboard with the demo sessions.</summary>
public abstract class TestSessionAppServiceTests<TStartupModule> : GroundStationApplicationTestBase<TStartupModule>
    where TStartupModule : IAbpModule
{
    private readonly ITestSessionAppService _sessionAppService;
    private readonly IDashboardAppService _dashboardAppService;

    protected TestSessionAppServiceTests()
    {
        _sessionAppService = GetRequiredService<ITestSessionAppService>();
        _dashboardAppService = GetRequiredService<IDashboardAppService>();
    }

    private async Task<TestSessionDto> SessionAsync(string name) =>
        await _sessionAppService.GetAsync((await _sessionAppService.GetListAsync()).Items.Single(s => s.Name == name).Id);

    private static CreateUpdateTestSessionDto Input(TestSessionDto session) => new()
    {
        Name = session.Name,
        Date = session.Date,
        EndTime = session.EndTime,
        Field = session.Field,
        Observer = session.Observer,
        Recorder = session.Recorder,
        WindSpeed = session.WindSpeed,
        WindGust = session.WindGust,
        Temperature = session.Temperature,
        ChecklistPassed = session.ChecklistPassed,
        ChecklistTotal = session.ChecklistTotal,
        Notes = session.Notes,
        Objectives = session.Objectives
            .Select(o => new TestObjectiveInputDto { Id = o.Id, CriterionId = o.CriterionId, Description = o.Description })
            .ToList()
    };

    [Fact]
    public async Task A_Completed_Session_Shows_Conditions_People_Objectives_And_Flights()
    {
        var list = (await _sessionAppService.GetListAsync()).Items;
        list.Single(s => s.Name == "Guest flights").CriterionIds.ShouldBe(["SC-6", "SC-7"]);
        var posHold = list.Single(s => s.Name == "PosHold tuning #2");
        (posHold.CriterionIds.Single(), posHold.FreeTaskCount).ShouldBe(("SC-2", 2));
        list.Single(s => s.Name == "Weather check").WindAboveLimit.ShouldBeTrue();

        var session = await SessionAsync("PosHold tuning #2");

        session.Status.ShouldBe(TestSessionStatus.Completed);
        (session.WindSpeed, session.WindGust, session.Temperature).ShouldBe((9.0, 14.0, 11.0));
        session.WindAboveLimit.ShouldBeFalse();
        (session.Observer, session.Recorder).ShouldBe(("umut", "ali"));
        session.Pilots.ShouldBe(["kaan"]);
        (session.ChecklistPassed, session.ChecklistTotal).ShouldBe((12, 12));
        (session.EndTime - session.Date).ShouldBe(TimeSpan.FromMinutes(75));
        session.Objectives.Select(o => (o.CriterionId, o.Result, o.EvidenceFlightNumber)).ShouldBe([
            ("SC-2", TestObjectiveResult.Passed, 22),
            (null, TestObjectiveResult.Passed, 21),
            (null, TestObjectiveResult.Passed, 22)
        ]);
        session.Objectives[0].CriterionTitle.ShouldBe("Position hold drift");
        session.Flights.Select(f => f.Number).ShouldBe([21, 22]);
        session.Flights[0].Notes.ShouldBe("Before tuning");
    }

    [Fact]
    public async Task Plan_Record_Mark_And_Complete_A_Session()
    {
        var planned = await _sessionAppService.CreateAsync(new CreateUpdateTestSessionDto
        {
            Name = "RTH accuracy",
            Date = new DateTime(2026, 12, 12, 7, 0, 0, DateTimeKind.Utc),
            Field = "North field",
            Observer = "umut",
            Objectives =
            [
                new TestObjectiveInputDto { CriterionId = "SC-3", Description = "5 RTH trials from 100 m" },
                new TestObjectiveInputDto { Description = "Measure the landing points with tape" }
            ]
        });
        planned.Status.ShouldBe(TestSessionStatus.Planned);
        planned.Objectives.ShouldAllBe(o => o.Result == TestObjectiveResult.Open);

        // After the field day (step 7): weather, checklist and a flight.
        var input = Input(planned);
        input.WindSpeed = 8;
        input.WindGust = 12;
        input.ChecklistPassed = input.ChecklistTotal = 12;
        input.EndTime = input.Date.AddHours(2);
        await _sessionAppService.UpdateAsync(planned.Id, input);
        var flight = (await _sessionAppService.GetLinkableFlightsAsync(planned.Id)).Single(f => f.Number == 19);
        flight.CurrentSessionName.ShouldBe("Battery RTH #1");
        var linked = await _sessionAppService.LinkFlightAsync(planned.Id, flight.Id);
        linked.Flights.ShouldHaveSingleItem().Number.ShouldBe(19);

        var exception = await Should.ThrowAsync<BusinessException>(() => _sessionAppService.CompleteAsync(planned.Id));
        exception.Code.ShouldBe(GroundStationDomainErrorCodes.TestSessionObjectivesOpen);

        await _sessionAppService.MarkObjectiveAsync(planned.Id, linked.Objectives[0].Id,
            new MarkTestObjectiveDto { Result = TestObjectiveResult.Failed, EvidenceFlightId = flight.Id });
        await _sessionAppService.MarkObjectiveAsync(planned.Id, linked.Objectives[1].Id,
            new MarkTestObjectiveDto { Result = TestObjectiveResult.Passed });
        var completed = await _sessionAppService.CompleteAsync(planned.Id);

        completed.Status.ShouldBe(TestSessionStatus.Completed);
        completed.Objectives[0].EvidenceFlightNumber.ShouldBe(19);
        (await SessionAsync("Battery RTH #1")).Flights.Select(f => f.Number).ShouldBe([20], "the flight moved");
    }

    [Fact]
    public async Task Unlinking_A_Flight_Removes_It_As_Evidence()
    {
        var session = await SessionAsync("PosHold tuning #2");
        var f22 = session.Flights.Single(f => f.Number == 22);

        var after = await _sessionAppService.UnlinkFlightAsync(session.Id, f22.Id);

        after.Flights.Select(f => f.Number).ShouldBe([21]);
        after.Objectives[0].EvidenceFlightId.ShouldBeNull();
        after.Objectives[0].Result.ShouldBe(TestObjectiveResult.Passed);
    }

    [Fact]
    public async Task A_Cancelled_Session_Keeps_Its_Reason_And_Takes_No_Flights()
    {
        var planned = await SessionAsync("Battery RTH #2");
        var cancelled = await _sessionAppService.CancelAsync(planned.Id, new CancelTestSessionDto { Reason = "Rain" });

        cancelled.Status.ShouldBe(TestSessionStatus.Cancelled);
        cancelled.CancelReason.ShouldBe("Rain");
        var flight = (await _sessionAppService.GetLinkableFlightsAsync(planned.Id)).First();
        (await Should.ThrowAsync<BusinessException>(() => _sessionAppService.LinkFlightAsync(planned.Id, flight.Id)))
            .Code.ShouldBe(GroundStationDomainErrorCodes.TestSessionCancelled);
        (await SessionAsync("Weather check")).CancelReason.ShouldBe("Wind 28 km/h, above the 15 km/h test limit.");

        var upload = new Flights.UploadFlightLogDto
        {
            File = new Volo.Abp.Content.RemoteStreamContent(new System.IO.MemoryStream([1]), "LOG00012.TXT"),
            TestSessionId = planned.Id
        };
        (await Should.ThrowAsync<BusinessException>(() => GetRequiredService<Flights.IFlightLogAppService>().UploadAsync(upload)))
            .Code.ShouldBe(GroundStationDomainErrorCodes.TestSessionCancelled);
    }

    [Fact]
    public async Task A_Completed_Session_Can_Be_Corrected_But_Not_Replanned()
    {
        var session = await SessionAsync("Failsafe trials");
        var input = Input(session);
        input.Notes = "Second trial repeated after a GPS glitch.";

        var saved = await _sessionAppService.UpdateAsync(session.Id, input);
        saved.Notes.ShouldBe("Second trial repeated after a GPS glitch.");
        saved.Objectives.ShouldAllBe(o => o.Result == TestObjectiveResult.Passed);

        input.Objectives.Add(new TestObjectiveInputDto { CriterionId = "SC-3", Description = "RTH from 100 m" });
        (await Should.ThrowAsync<BusinessException>(() => _sessionAppService.UpdateAsync(session.Id, input)))
            .Code.ShouldBe(GroundStationDomainErrorCodes.TestSessionObjectivesLocked);

        var objective = saved.Objectives[1];
        var corrected = await _sessionAppService.MarkObjectiveAsync(session.Id, objective.Id,
            new MarkTestObjectiveDto { Result = TestObjectiveResult.Failed, EvidenceFlightId = objective.EvidenceFlightId });
        corrected.Objectives[1].Result.ShouldBe(TestObjectiveResult.Failed);
        (await Should.ThrowAsync<BusinessException>(() => _sessionAppService.MarkObjectiveAsync(session.Id, objective.Id,
                new MarkTestObjectiveDto { Result = TestObjectiveResult.Open })))
            .Code.ShouldBe(GroundStationDomainErrorCodes.TestSessionResultRequired);
    }

    [Fact]
    public async Task Dashboard_Counts_No_Synthetic_Data_By_Default()
    {
        // All demo flights and sessions are synthetic: nothing has been measured on the real drone yet.
        var dashboard = await _dashboardAppService.GetAsync();

        dashboard.IncludesSynthetic.ShouldBeFalse();
        dashboard.SyntheticFlightCount.ShouldBe(8);
        dashboard.Criteria.ShouldAllBe(c => c.State == CriterionState.Open);
        dashboard.Criteria.Single(c => c.Id == "SC-4").Summary.ShouldBe("No trials yet (3 needed)");
        dashboard.Criteria.Single(c => c.Id == "SC-9").Summary.ShouldBe("Not yet tested");
        (dashboard.MandatoryPassed, dashboard.MandatoryTotal).ShouldBe((0, 10));
        (dashboard.FlightsAnalysed, dashboard.CompletedSessionCount).ShouldBe((0, 0));
        dashboard.RecentFlights.ShouldBeEmpty();
        dashboard.NextSession.ShouldBeNull("the planned demo session is synthetic too");
    }

    [Fact]
    public async Task Dashboard_Shows_The_Success_Criteria_Of_The_Demo_Data()
    {
        var dashboard = await _dashboardAppService.GetAsync(includeSynthetic: true);
        var criteria = dashboard.Criteria.ToDictionary(c => c.Id);

        dashboard.IncludesSynthetic.ShouldBeTrue();
        criteria.Keys.ShouldBe(SuccessCriteriaCatalog.All.Select(c => c.Id));
        criteria["SC-2"].State.ShouldBe(CriterionState.Pass);
        criteria["SC-2"].Summary.ShouldBe("1.2 m RMS · 2.4 m max · altitude 0.4 m RMS (#22)");
        criteria["SC-2"].EvidenceFlightNumber.ShouldBe(22);
        criteria["SC-3"].State.ShouldBe(CriterionState.Open);
        criteria["SC-4"].Summary.ShouldBe("2/2 so far, 3 needed · last: response 0.5 s (#18)");
        (criteria["SC-4"].TotalTrials, criteria["SC-4"].TotalPassed).ShouldBe((2, 2));
        criteria["SC-5"].Summary.ShouldBe("1/1 so far, 3 needed · last: error 13 mAh, 20 % left (#20)");
        criteria["SC-6"].Summary.ShouldStartWith("1/1 so far, 5 needed");
        criteria["SC-7"].State.ShouldBe(CriterionState.Pass);
        criteria["SC-7"].Summary.ShouldBe("Passed in Guest flights");
        criteria["SC-9"].Summary.ShouldBe("Not yet tested", "demo logs are not decoded blackbox logs");
        (dashboard.MandatoryPassed, dashboard.MandatoryTotal).ShouldBe((2, 10));
        dashboard.MandatoryNotPassed.First().ShouldBe("SC-1");
        dashboard.RecentFlights.ShouldAllBe(f => f.IsSynthetic);
    }

    [Fact]
    public async Task Flights_Of_A_Windy_Session_Do_Not_Count()
    {
        // 22.0.E1: with 20 km/h mean wind the hover of #22 is not comparable with SC-2.
        var session = await SessionAsync("PosHold tuning #2");
        var input = Input(session);
        input.WindSpeed = 20;
        await _sessionAppService.UpdateAsync(session.Id, input);

        var criteria = (await _dashboardAppService.GetAsync(includeSynthetic: true)).Criteria.ToDictionary(c => c.Id);

        criteria["SC-2"].State.ShouldBe(CriterionState.Open);
        (await SessionAsync("PosHold tuning #2")).WindAboveLimit.ShouldBeTrue();
    }
}
