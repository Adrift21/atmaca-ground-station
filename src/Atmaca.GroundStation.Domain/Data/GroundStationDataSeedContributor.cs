using System;
using System.Threading.Tasks;
using Atmaca.GroundStation.Identity;
using Atmaca.GroundStation.Pilots;
using Microsoft.Extensions.Options;
using Volo.Abp.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Guids;
using Volo.Abp.Identity;

namespace Atmaca.GroundStation.Data;

/// <summary>
/// Seeds the reference data that every installation needs (the two transmitter profiles, the roles Administrator
/// and Analyst with the Analyst grants) and, unless disabled in <see cref="GroundStationDemoDataOptions"/>, the
/// illustrative data of the mock-ups. One contributor, so the order of these steps is fixed.
/// </summary>
public class GroundStationDataSeedContributor : IDataSeedContributor, ITransientDependency
{
    private readonly IRepository<PilotProfile, Guid> _pilotProfileRepository;
    private readonly GroundStationRoleSeeder _roleSeeder;
    private readonly GroundStationDemoDataSeeder _demoDataSeeder;
    private readonly IGuidGenerator _guidGenerator;
    private readonly GroundStationDemoDataOptions _demoDataOptions;

    public GroundStationDataSeedContributor(
        IRepository<PilotProfile, Guid> pilotProfileRepository,
        GroundStationRoleSeeder roleSeeder,
        GroundStationDemoDataSeeder demoDataSeeder,
        IGuidGenerator guidGenerator,
        IOptions<GroundStationDemoDataOptions> demoDataOptions)
    {
        _pilotProfileRepository = pilotProfileRepository;
        _roleSeeder = roleSeeder;
        _demoDataSeeder = demoDataSeeder;
        _guidGenerator = guidGenerator;
        _demoDataOptions = demoDataOptions.Value;
    }

    public async Task SeedAsync(DataSeedContext context)
    {
        var ownerProfile = await GetOrCreateProfileAsync(new PilotProfile(
            _guidGenerator.Create(),
            PilotProfileConsts.OwnerProfileName,
            PilotType.Owner,
            AllowedFlightModes.Easy | AllowedFlightModes.Normal | AllowedFlightModes.Sport,
            lockedSwitches: null,
            fenceAlwaysOn: false));

        // Guest: SB fixed to EASY, SC fixed to FENCE ON, SF without effect (mock-up "Transmitter layout").
        var guestProfile = await GetOrCreateProfileAsync(new PilotProfile(
            _guidGenerator.Create(),
            PilotProfileConsts.GuestProfileName,
            PilotType.Guest,
            AllowedFlightModes.Easy,
            lockedSwitches: "SB,SC,SF",
            fenceAlwaysOn: true));

        await _roleSeeder.SeedAsync(context.TenantId);

        if (_demoDataOptions.IsEnabled)
        {
            // Same initial password as the admin account (GroundStationDbMigrationService), ABP's default otherwise.
            var initialPassword = context[IdentityDataSeedContributor.AdminPasswordPropertyName] as string;
            await _demoDataSeeder.SeedAsync(ownerProfile, guestProfile,
                string.IsNullOrWhiteSpace(initialPassword) ? GroundStationConsts.AdminPasswordDefaultValue : initialPassword);
        }
    }

    private async Task<PilotProfile> GetOrCreateProfileAsync(PilotProfile profile)
    {
        var existing = await _pilotProfileRepository.FindAsync(p => p.Name == profile.Name);
        return existing ?? await _pilotProfileRepository.InsertAsync(profile, autoSave: true);
    }
}
