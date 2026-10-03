using System;
using System.Linq;
using System.Threading.Tasks;
using Atmaca.GroundStation.Flights;
using Atmaca.GroundStation.ParameterSets;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Modularity;
using Xunit;

namespace Atmaca.GroundStation.Pilots;

/// <summary>UC-17 and the KVKK rules (NFR-L5) against the demo pilots kaan #1, elif #2, umut #3, ali #4, #5 erased.</summary>
public abstract class PilotAppServiceTests<TStartupModule> : GroundStationApplicationTestBase<TStartupModule>
    where TStartupModule : IAbpModule
{
    private readonly IPilotAppService _pilotAppService;
    private readonly IFlightAppService _flightAppService;
    private readonly ISafetyParameterSetAppService _parameterSetAppService;

    protected PilotAppServiceTests()
    {
        _pilotAppService = GetRequiredService<IPilotAppService>();
        _flightAppService = GetRequiredService<IFlightAppService>();
        _parameterSetAppService = GetRequiredService<ISafetyParameterSetAppService>();
    }

    private async Task<PilotListItemDto> GetPilotAsync(string name) =>
        (await _pilotAppService.GetListAsync(new GetPilotListInput())).Items.Single(p => p.Name == name);

    private async Task<(PilotProfileLookupDto Owner, PilotProfileLookupDto Guest, ParameterSetLookupDto OwnerSet,
        ParameterSetLookupDto GuestSet)> GetOptionsAsync()
    {
        var options = await _pilotAppService.GetFormOptionsAsync(null);
        return (options.Profiles.Single(p => p.Type == PilotType.Owner),
            options.Profiles.Single(p => p.Type == PilotType.Guest),
            options.ParameterSets.Single(s => s.Name == "Owner – Field"),
            options.ParameterSets.Single(s => s.Name == "Guest – Park"));
    }

    [Fact]
    public async Task Form_Options_Offer_The_Latest_Set_Versions()
    {
        var options = await _pilotAppService.GetFormOptionsAsync(null);

        options.Profiles.Select(p => p.Name).ShouldBe([PilotProfileConsts.OwnerProfileName, PilotProfileConsts.GuestProfileName]);
        options.ParameterSets.Select(s => $"{s.Name} v{s.Version}")
            .ShouldBe(["Owner – Field v4", "Guest – Park v2", "Guest – Picnic v1"]);
        options.ParameterSets.ShouldAllBe(s => s.IsLatest);
    }

    [Fact]
    public async Task New_Pilot_Gets_The_Next_Number()
    {
        var (_, guest, _, guestSet) = await GetOptionsAsync();

        var deniz = await _pilotAppService.CreateAsync(new CreateUpdatePilotDto
        {
            Name = "deniz",
            Type = PilotType.Guest,
            PilotProfileId = guest.Id,
            SafetyParameterSetId = guestSet.Id,
            DataConsent = true,
            DataConsentDate = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc)
        });

        deniz.Number.ShouldBe(6);
        deniz.DataConsent.ShouldBeTrue();
        (await _pilotAppService.GetListAsync(new GetPilotListInput())).Items.Count.ShouldBe(6);
    }

    [Fact]
    public async Task A_Guest_Needs_A_Guest_Set_And_The_Guest_Profile()
    {
        var (owner, guest, ownerSet, guestSet) = await GetOptionsAsync();
        CreateUpdatePilotDto Guest(Guid profileId, Guid setId) => new()
        {
            Name = "deniz", Type = PilotType.Guest, PilotProfileId = profileId, SafetyParameterSetId = setId
        };

        (await Should.ThrowAsync<BusinessException>(() => _pilotAppService.CreateAsync(Guest(guest.Id, ownerSet.Id))))
            .Code.ShouldBe(GroundStationDomainErrorCodes.PilotGuestNeedsGuestSet);
        (await Should.ThrowAsync<BusinessException>(() => _pilotAppService.CreateAsync(Guest(owner.Id, guestSet.Id))))
            .Code.ShouldBe(GroundStationDomainErrorCodes.PilotGuestNeedsGuestProfile);

        // Turning the owner into a guest while keeping his owner settings is refused as well.
        var kaan = await _pilotAppService.GetAsync((await GetPilotAsync("kaan")).Id);
        await Should.ThrowAsync<BusinessException>(() => _pilotAppService.UpdateAsync(kaan.Id, new CreateUpdatePilotDto
        {
            Name = kaan.Name, Type = PilotType.Guest, PilotProfileId = kaan.PilotProfileId,
            SafetyParameterSetId = kaan.SafetyParameterSetId, DataConsent = true
        }));
    }

    [Fact]
    public async Task Without_Consent_Flights_Are_Not_Linked_By_Name()
    {
        var elif = await _pilotAppService.GetAsync((await GetPilotAsync("elif")).Id);

        await _pilotAppService.UpdateAsync(elif.Id, new CreateUpdatePilotDto
        {
            Name = elif.Name, Type = elif.Type, PilotProfileId = elif.PilotProfileId,
            SafetyParameterSetId = elif.SafetyParameterSetId, ShgmRegistered = elif.ShgmRegistered,
            RegistrationDate = elif.RegistrationDate, DataConsent = false
        });

        var f23 = (await _flightAppService.GetListAsync(new GetFlightListInput())).Items.Single(f => f.Number == 23);
        f23.PilotName.ShouldBe("Pilot #2");
        (await _flightAppService.GetFilterOptionsAsync()).Pilots.ShouldContain(p => p.Name == "Pilot #2");
        (await _flightAppService.GetFilterOptionsAsync()).Pilots.ShouldNotContain(p => p.Name == "elif");
        (await _parameterSetAppService.GetListAsync()).Items.Single(s => s.Name == "Guest – Park")
            .AssignedPilots.ShouldNotContain("elif");

        // The administration still shows the real name, marked "no consent".
        var listed = await GetPilotAsync("elif");
        listed.DataConsent.ShouldBeFalse();
    }

    [Fact]
    public async Task Erase_Anonymises_The_Pilot_And_Its_Flights()
    {
        var elif = await GetPilotAsync("elif");

        await _pilotAppService.EraseAsync(elif.Id);

        var erased = await _pilotAppService.GetAsync(elif.Id);
        erased.Name.ShouldBe("Pilot #2");
        erased.IsErased.ShouldBeTrue();
        erased.RegistrationDate.ShouldBeNull();
        erased.DataConsentDate.ShouldBeNull();

        (await _flightAppService.GetListAsync(new GetFlightListInput())).Items
            .Single(f => f.Number == 23).PilotName.ShouldBe("Pilot #2");

        (await Should.ThrowAsync<BusinessException>(() => _pilotAppService.UpdateAsync(elif.Id, new CreateUpdatePilotDto
        {
            Name = "elif", Type = PilotType.Guest, PilotProfileId = erased.PilotProfileId,
            SafetyParameterSetId = erased.SafetyParameterSetId
        }))).Code.ShouldBe(GroundStationDomainErrorCodes.PilotErased);
    }

    [Fact]
    public async Task Deleted_Pilot_Leaves_The_Lists_But_Keeps_Its_Name_On_The_Flights()
    {
        var elif = await GetPilotAsync("elif");

        await _pilotAppService.DeleteAsync(elif.Id);

        (await _pilotAppService.GetListAsync(new GetPilotListInput())).Items.ShouldNotContain(p => p.Id == elif.Id);
        var withDeleted = (await _pilotAppService.GetListAsync(new GetPilotListInput { IncludeDeleted = true })).Items;
        withDeleted.Single(p => p.Id == elif.Id).IsDeleted.ShouldBeTrue();
        withDeleted.Last().Id.ShouldBe(elif.Id);

        // Who flew stays visible and filterable; new assignments no longer see the pilot.
        (await _flightAppService.GetListAsync(new GetFlightListInput())).Items
            .Single(f => f.Number == 23).PilotName.ShouldBe("elif");
        (await _flightAppService.GetFilterOptionsAsync()).Pilots
            .ShouldContain(p => p.Id == elif.Id && p.Name == "elif (deleted)");
        (await _flightAppService.GetListAsync(new GetFlightListInput { PilotId = elif.Id })).Items
            .Select(f => f.Number).ShouldBe([23]);
        (await _parameterSetAppService.GetListAsync()).Items.Single(s => s.Name == "Guest – Park")
            .AssignedPilots.ShouldNotContain("elif");
    }

    [Fact]
    public async Task Numbers_Of_Deleted_Pilots_Are_Not_Given_Again()
    {
        var (_, guest, _, guestSet) = await GetOptionsAsync();
        CreateUpdatePilotDto Guest(string name) => new()
        {
            Name = name, Type = PilotType.Guest, PilotProfileId = guest.Id, SafetyParameterSetId = guestSet.Id
        };

        var deniz = await _pilotAppService.CreateAsync(Guest("deniz"));
        await _pilotAppService.DeleteAsync(deniz.Id);
        var efe = await _pilotAppService.CreateAsync(Guest("efe"));

        deniz.Number.ShouldBe(6);
        efe.Number.ShouldBe(7);
    }

    [Fact]
    public async Task Deleted_Pilot_Can_Still_Be_Erased()
    {
        var umut = await GetPilotAsync("umut");
        await _pilotAppService.DeleteAsync(umut.Id);

        await _pilotAppService.EraseAsync(umut.Id);

        var listed = (await _pilotAppService.GetListAsync(new GetPilotListInput { IncludeDeleted = true })).Items
            .Single(p => p.Id == umut.Id);
        listed.Name.ShouldBe("Pilot #3");
        listed.IsErased.ShouldBeTrue();
        listed.IsDeleted.ShouldBeTrue();
    }
}
