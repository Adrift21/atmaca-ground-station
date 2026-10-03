using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Atmaca.GroundStation.Pilots;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Modularity;
using Xunit;

namespace Atmaca.GroundStation.ParameterSets;

/// <summary>UC-23 and UC-24 with the demo sets (SCN-07).</summary>
public abstract class ParameterSetAppServiceTests<TStartupModule> : GroundStationApplicationTestBase<TStartupModule>
    where TStartupModule : IAbpModule
{
    private readonly ISafetyParameterSetAppService _setAppService;
    private readonly IConfigurationScriptAppService _scriptAppService;
    private readonly IRepository<Pilot, Guid> _pilotRepository;

    protected ParameterSetAppServiceTests()
    {
        _setAppService = GetRequiredService<ISafetyParameterSetAppService>();
        _scriptAppService = GetRequiredService<IConfigurationScriptAppService>();
        _pilotRepository = GetRequiredService<IRepository<Pilot, Guid>>();
    }

    private async Task<SafetyParameterSetDto> LatestAsync(string name) =>
        await _setAppService.GetAsync((await _setAppService.GetListAsync()).Items.Single(s => s.Name == name).Id);

    [Fact]
    public async Task A_Set_Shows_Its_Values_Versions_And_Pilots()
    {
        var park = await LatestAsync("Guest – Park");

        park.Version.ShouldBe(2);
        park.IsLatest.ShouldBeTrue();
        park.Type.ShouldBe(PilotType.Guest);
        park.Versions.Select(v => v.Version).ShouldBe([2, 1]);
        park.Values.RadiusR.ShouldBe(50);
        park.Values.LandingReservePercent.ShouldBe(20);
        park.Values.FenceReturnAltitude.ShouldBe(12);
        park.AssignedPilots.ShouldBe(["ali", "elif", "umut", "Pilot #5"], ignoreOrder: true);

        var v1 = await _setAppService.GetAsync(park.Versions.Single(v => v.Version == 1).Id);
        v1.IsLatest.ShouldBeFalse();
        v1.Values.RadiusR.ShouldBe(40);
    }

    [Fact]
    public async Task Editing_Stores_The_Next_Version_And_Moves_The_Pilots()
    {
        var park = await LatestAsync("Guest – Park");
        park.Values.RadiusR = 60;

        var v3 = await _setAppService.CreateVersionAsync(park.Id, park.Values);

        v3.Version.ShouldBe(3);
        v3.Values.RadiusR.ShouldBe(60);
        (await _setAppService.GetAsync(park.Id)).Values.RadiusR.ShouldBe(50, "v2 stays unchanged");
        var elif = await WithUnitOfWorkAsync(() => _pilotRepository.SingleAsync(p => p.Name == "elif"));
        elif.SafetyParameterSetId.ShouldBe(v3.Id);
        v3.AssignedPilots.ShouldContain("elif");

        // An earlier version is read-only (UC-23 POST-1).
        var exception = await Should.ThrowAsync<BusinessException>(() => _setAppService.CreateVersionAsync(park.Id, park.Values));
        exception.Code.ShouldBe(GroundStationDomainErrorCodes.ParameterSetNotLatest);
    }

    [Fact]
    public async Task SCN_07_Copy_Park_Fix_The_Validation_Error_And_Save_As_Version_1()
    {
        var values = (await LatestAsync("Guest – Park")).Values;
        values.RadiusR = 40;
        values.AltitudeH = 20;
        values.ReleaseMarginM = 10;
        values.EasyMaxSpeed = 4;
        values.FenceReturnAltitude = 30;
        var input = new CreateSafetyParameterSetDto { Name = "Guest – Lake", Type = PilotType.Guest, Values = values };

        (await _setAppService.ValidateAsync(new ValidateSafetyParameterSetDto { Type = PilotType.Guest, Values = values }))
            .ShouldHaveSingleItem().Message.ShouldBe(
                "Fence-return altitude (30 m) must be lower than H − m (20 − 10 = 10 m) for a guest set.");
        var exception = await Should.ThrowAsync<SafetyParameterSetInvalidException>(() => _setAppService.CreateAsync(input));
        exception.Violations.ShouldHaveSingleItem().Field.ShouldBe(SafetyParameterFields.FenceReturnAltitude);

        values.FenceReturnAltitude = 8;
        var lake = await _setAppService.CreateAsync(input);

        lake.Version.ShouldBe(1);
        lake.Values.FenceReturnAltitude.ShouldBe(8);
        (await _setAppService.GetListAsync()).Items.ShouldContain(s => s.Name == "Guest – Lake");
    }

    [Fact]
    public async Task Set_Names_Are_Unique()
    {
        var input = new CreateSafetyParameterSetDto
        {
            Name = " Guest – Park ",
            Type = PilotType.Guest,
            Values = await _setAppService.GetDefaultsAsync(PilotType.Guest)
        };

        (await Should.ThrowAsync<BusinessException>(() => _setAppService.CreateAsync(input)))
            .Code.ShouldBe(GroundStationDomainErrorCodes.ParameterSetNameExists);
    }

    [Fact]
    public async Task Defaults_Are_Valid_For_Both_Types()
    {
        foreach (var type in new[] { PilotType.Owner, PilotType.Guest })
        {
            var defaults = await _setAppService.GetDefaultsAsync(type);
            (await _setAppService.ValidateAsync(new ValidateSafetyParameterSetDto { Type = type, Values = defaults }))
                .ShouldBeEmpty();
        }
    }

    [Fact]
    public async Task Sets_And_Pilots_Warn_While_The_Latest_Version_Is_Not_On_The_Drone()
    {
        // Demo scripts: Owner – Field v4 and Guest – Park v2 are on ATMACA-1, Guest – Picnic v1 has no script yet.
        var list = (await _setAppService.GetListAsync()).Items;
        list.Single(s => s.Name == "Owner – Field").Drones.ShouldHaveSingleItem().LoadedVersion.ShouldBe(4);
        list.Single(s => s.Name == "Guest – Park").Drones.Single().LoadedVersion.ShouldBe(2);
        var picnic = list.Single(s => s.Name == "Guest – Picnic").Drones.Single();
        (picnic.DroneName, picnic.LoadedVersion).ShouldBe(("ATMACA-1", null));

        // A new version is not on the drone until its script is generated.
        var park = await LatestAsync("Guest – Park");
        park.Values.RadiusR = 55;
        var v3 = await _setAppService.CreateVersionAsync(park.Id, park.Values);
        v3.Drones.Single().LoadedVersion.ShouldBe(2);

        var pilots = (await GetRequiredService<Pilots.IPilotAppService>().GetListAsync(new Pilots.GetPilotListInput())).Items;
        var elif = pilots.Single(p => p.Name == "elif");
        elif.ParameterSetVersion.ShouldBe(3, "pilots move to the new version");
        elif.ParameterSetDrones.Single().LoadedVersion.ShouldBe(2);

        var drone = (await _scriptAppService.GetOptionsAsync(v3.Id)).Drones.Single();
        await _scriptAppService.GenerateAsync(v3.Id, new GenerateConfigurationScriptDto { DroneId = drone.Id, FirmwareVersion = "9.1.0", FirstSlot = 0 });
        (await _setAppService.GetAsync(v3.Id)).Drones.Single().LoadedVersion.ShouldBe(3);
    }

    [Fact]
    public async Task Suggest_K_Is_The_Median_Of_The_Analysed_Return_Costs()
    {
        // Demo flights #17 (0.88), #18 (0.85) and #20 (0.93) flew RTH segments with 3000 mAh batteries.
        var suggestion = await _setAppService.GetReturnCostSuggestionAsync(new GetReturnCostSuggestionInput { NominalCapacity = 3000 });

        suggestion.Median.ShouldBe(0.88);
        suggestion.Flights.Select(f => f.Number).ShouldBe([20, 18, 17]);
        (Math.Round(suggestion.Min!.Value, 2), Math.Round(suggestion.Max!.Value, 2)).ShouldBe((0.85, 0.93));

        // Mock-up "Suggest k": RTH distance and charge used per flight.
        suggestion.Flights.Select(f => (f.ReturnDistance, f.ReturnCharge)).ShouldBe([(322.0, 298.0), (262.0, 224.0), (104.0, 92.0)]);
        suggestion.DroneName.ShouldBe("ATMACA-1");

        // 23.0.E2: another battery type has no flights, so k is not suggested.
        var none = await _setAppService.GetReturnCostSuggestionAsync(new GetReturnCostSuggestionInput { NominalCapacity = 2200 });
        none.Median.ShouldBeNull();
        none.Flights.ShouldBeEmpty();
        none.MinimumFlights.ShouldBe(3);
    }

    [Fact]
    public async Task Script_Is_Generated_Recorded_Once_And_Downloadable()
    {
        var picnic = await LatestAsync("Guest – Picnic");
        var options = await _scriptAppService.GetOptionsAsync(picnic.Id);
        options.Violations.ShouldBeEmpty();
        options.Templates.ShouldHaveSingleItem().FirmwareSeries.ShouldBe("9.1");
        options.Templates[0].SlotCount.ShouldBe(37);
        var drone = options.Drones.ShouldHaveSingleItem();
        drone.FirmwareVersion.ShouldBe("9.1.0");
        drone.TemplateId.ShouldBe("inav-9.1");
        options.DefaultFirstSlot.ShouldBe(0);
        options.Scripts.ShouldBeEmpty();

        var input = new GenerateConfigurationScriptDto { DroneId = drone.Id, FirmwareVersion = "9.1", FirstSlot = 10 };
        var script = await _scriptAppService.GenerateAsync(picnic.Id, input);

        script.IsNew.ShouldBeTrue();
        script.HashVerified.ShouldBeTrue();
        (script.FirstSlot, script.LastSlot, script.SlotCount).ShouldBe((10, 46, 37));
        script.Firmware.ShouldBe("INAV 9.1.x");
        script.GeneratedBy.ShouldBe("admin");
        script.Text.ShouldStartWith("# ATMACA configuration script - paste into the INAV CLI\n# Set: Guest - Picnic, v1, guest\n");
        script.Text.ShouldEndWith("\nsave\n");
        script.Explanations.Select(e => e.Slot).ShouldBe(Enumerable.Range(10, 37));
        script.Notes.ShouldNotBeEmpty();
        script.PreviousScriptId.ShouldBeNull();

        var again = await _scriptAppService.GenerateAsync(picnic.Id, input);
        again.IsNew.ShouldBeFalse();
        again.Id.ShouldBe(script.Id);

        var stored = await _scriptAppService.GetAsync(script.Id);
        stored.Text.ShouldBe(script.Text);
        stored.Explanations.Count.ShouldBe(37);

        var file = await _scriptAppService.GetFileAsync(script.Id);
        file.FileName.ShouldBe("ATMACA_Guest-Picnic_v1_inav9.1_lc10.txt");
        file.ContentType.ShouldBe("text/plain");
        using var reader = new StreamReader(file.GetStream());
        (await reader.ReadToEndAsync()).ShouldBe(script.Text);

        (await _scriptAppService.GetOptionsAsync(picnic.Id)).DefaultFirstSlot.ShouldBe(10);
    }

    [Fact]
    public async Task Show_Differences_To_The_Previous_Script()
    {
        var park = await LatestAsync("Guest – Park");
        var drone = (await _scriptAppService.GetOptionsAsync(park.Id)).Drones.Single();
        var input = new GenerateConfigurationScriptDto { DroneId = drone.Id, FirmwareVersion = "9.1.0", FirstSlot = 0 };
        var first = await _scriptAppService.GenerateAsync(park.Id, input);
        (await _scriptAppService.GetDiffAsync(first.Id)).ShouldBeNull();

        park.Values.RadiusR = 60;
        var v3 = await _setAppService.CreateVersionAsync(park.Id, park.Values);
        var second = await _scriptAppService.GenerateAsync(v3.Id, input);

        second.PreviousScriptId.ShouldBe(first.Id);
        var diff = (await _scriptAppService.GetDiffAsync(second.Id)).ShouldNotBeNull();
        diff.PreviousSetVersion.ShouldBe(2);
        diff.Lines.Where(l => l.Kind == "-").Select(l => l.Text).ShouldContain("logic 0 1 -1 2 2 1 0 50 0");
        diff.Lines.Where(l => l.Kind == "+").Select(l => l.Text).ShouldContain("logic 0 1 -1 2 2 1 0 60 0");
        diff.Lines.Where(l => l.Kind == "+").Select(l => l.Text).ShouldContain("# Set: Guest - Park, v3, guest");
        diff.Added.ShouldBe(diff.Removed);
        (await _scriptAppService.GetOptionsAsync(v3.Id)).Scripts.Select(s => s.SetVersion).ShouldBe([3, 2]);
    }

    [Fact]
    public async Task Unsupported_Firmware_And_Missing_Slots_Are_Reported()
    {
        var owner = await LatestAsync("Owner – Field");
        var drone = (await _scriptAppService.GetOptionsAsync(owner.Id)).Drones.Single();

        (await Should.ThrowAsync<BusinessException>(() => _scriptAppService.GenerateAsync(owner.Id,
                new GenerateConfigurationScriptDto { DroneId = drone.Id, FirmwareVersion = "8.0", FirstSlot = 0 })))
            .Code.ShouldBe(GroundStationDomainErrorCodes.ScriptFirmwareUnsupported);

        var slots = await Should.ThrowAsync<BusinessException>(() => _scriptAppService.GenerateAsync(owner.Id,
            new GenerateConfigurationScriptDto { DroneId = drone.Id, FirmwareVersion = "9.1", FirstSlot = 50 }));
        slots.Code.ShouldBe(GroundStationDomainErrorCodes.ScriptNotEnoughSlots);
        slots.Data["Required"].ShouldBe(40);
    }
}
