using Atmaca.GroundStation.Fleet;
using Atmaca.GroundStation.Flights;
using Atmaca.GroundStation.ParameterSets;
using Atmaca.GroundStation.Pilots;
using Atmaca.GroundStation.TestSessions;
using Microsoft.EntityFrameworkCore;
using Volo.Abp;
using Volo.Abp.EntityFrameworkCore.Modeling;

namespace Atmaca.GroundStation.EntityFrameworkCore;

public static class GroundStationDbContextModelCreatingExtensions
{
    public static void ConfigureGroundStation(this ModelBuilder builder)
    {
        Check.NotNull(builder, nameof(builder));

        ConfigurePilots(builder);
        ConfigureFleet(builder);
        ConfigureParameterSets(builder);
        ConfigureTestSessions(builder);
        ConfigureFlights(builder);
    }

    private static string Table(string name) => GroundStationConsts.DbTablePrefix + name;

    private static void ConfigurePilots(ModelBuilder builder)
    {
        builder.Entity<PilotProfile>(b =>
        {
            b.ToTable(Table("PilotProfiles"), GroundStationConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Name).IsRequired().HasMaxLength(PilotProfileConsts.MaxNameLength);
            b.Property(x => x.LockedSwitches).HasMaxLength(PilotProfileConsts.MaxLockedSwitchesLength);
            b.HasIndex(x => x.Name).IsUnique();
        });

        builder.Entity<Pilot>(b =>
        {
            b.ToTable(Table("Pilots"), GroundStationConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Name).IsRequired().HasMaxLength(PilotConsts.MaxNameLength);
            b.HasIndex(x => x.Number).IsUnique();
            b.HasOne<PilotProfile>().WithMany().HasForeignKey(x => x.PilotProfileId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<SafetyParameterSet>().WithMany().HasForeignKey(x => x.SafetyParameterSetId).OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureFleet(ModelBuilder builder)
    {
        builder.Entity<Drone>(b =>
        {
            b.ToTable(Table("Drones"), GroundStationConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Name).IsRequired().HasMaxLength(DroneConsts.MaxNameLength);
            b.Property(x => x.Frame).HasMaxLength(DroneConsts.MaxFrameLength);
            b.Property(x => x.FirmwareVersion).HasMaxLength(DroneConsts.MaxFirmwareVersionLength);
        });

        builder.Entity<Battery>(b =>
        {
            b.ToTable(Table("Batteries"), GroundStationConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Label).IsRequired().HasMaxLength(BatteryConsts.MaxLabelLength);
        });
    }

    private static void ConfigureParameterSets(ModelBuilder builder)
    {
        builder.Entity<SafetyParameterSet>(b =>
        {
            b.ToTable(Table("SafetyParameterSets"), GroundStationConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Name).IsRequired().HasMaxLength(SafetyParameterSetConsts.MaxNameLength);
            b.HasIndex(x => new { x.Name, x.Version }).IsUnique();
            b.HasOne<SafetyParameterSet>().WithMany().HasForeignKey(x => x.PreviousVersionId).OnDelete(DeleteBehavior.Restrict);

            // Value objects are stored as columns of the set table: FenceRule_RadiusR, …
            b.OwnsOne(x => x.FenceRule);
            b.OwnsOne(x => x.BatteryRthRule);
            b.OwnsOne(x => x.ReturnSettings);
            b.Navigation(x => x.FenceRule).IsRequired();
            b.Navigation(x => x.BatteryRthRule).IsRequired();
            b.Navigation(x => x.ReturnSettings).IsRequired();
        });

        builder.Entity<ConfigurationScript>(b =>
        {
            b.ToTable(Table("ConfigurationScripts"), GroundStationConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.FirmwareVersion).IsRequired().HasMaxLength(ConfigurationScriptConsts.MaxFirmwareVersionLength);
            b.Property(x => x.Text).IsRequired();
            b.Property(x => x.Hash).IsRequired().HasMaxLength(ConfigurationScriptConsts.HashLength);
            b.Property(x => x.GeneratedBy).HasMaxLength(ConfigurationScriptConsts.MaxGeneratedByLength);
            b.HasOne<SafetyParameterSet>().WithMany().HasForeignKey(x => x.SafetyParameterSetId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Drone>().WithMany().HasForeignKey(x => x.DroneId).OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureTestSessions(ModelBuilder builder)
    {
        builder.Entity<TestSession>(b =>
        {
            b.ToTable(Table("TestSessions"), GroundStationConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Name).IsRequired().HasMaxLength(TestSessionConsts.MaxNameLength);
            b.Property(x => x.Field).IsRequired().HasMaxLength(TestSessionConsts.MaxFieldLength);
            b.Property(x => x.Observer).HasMaxLength(TestSessionConsts.MaxObserverLength);
            b.Property(x => x.Recorder).HasMaxLength(TestSessionConsts.MaxRecorderLength);
            b.Property(x => x.CancelReason).HasMaxLength(TestSessionConsts.MaxCancelReasonLength);
            b.Property(x => x.Notes).HasMaxLength(TestSessionConsts.MaxNotesLength);
            b.Ignore(x => x.IsWindAboveLimit);
            b.HasIndex(x => x.Date);
            b.HasMany(x => x.Objectives).WithOne().HasForeignKey(x => x.TestSessionId).IsRequired()
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<TestObjective>(b =>
        {
            b.ToTable(Table("TestObjectives"), GroundStationConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.CriterionId).HasMaxLength(TestSessionConsts.MaxCriterionIdLength);
            b.Property(x => x.Description).IsRequired().HasMaxLength(TestSessionConsts.MaxObjectiveLength);
            b.Ignore(x => x.Label);
            b.HasIndex(x => new { x.TestSessionId, x.Position });
            // The evidence flight may be deleted with its log; the objective then has no evidence.
            b.HasOne<Flight>().WithMany().HasForeignKey(x => x.EvidenceFlightId).OnDelete(DeleteBehavior.SetNull);
        });
    }

    private static void ConfigureFlights(ModelBuilder builder)
    {
        builder.Entity<FlightLog>(b =>
        {
            b.ToTable(Table("FlightLogs"), GroundStationConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.FileName).IsRequired().HasMaxLength(FlightLogConsts.MaxFileNameLength);
            b.Property(x => x.Checksum).IsRequired().HasMaxLength(FlightLogConsts.ChecksumLength).IsFixedLength();
            b.Property(x => x.BlobName).IsRequired().HasMaxLength(FlightLogConsts.MaxBlobNameLength);
            b.Property(x => x.StatusMessage).HasMaxLength(FlightLogConsts.MaxStatusMessageLength);
            b.Property(x => x.FirmwareVersion).HasMaxLength(FlightLogConsts.MaxFirmwareVersionLength);
            b.Property(x => x.Notes).HasMaxLength(FlightLogConsts.MaxNotesLength);
            b.HasIndex(x => x.Checksum).IsUnique();
            b.HasMany(x => x.Flights).WithOne().HasForeignKey(x => x.FlightLogId).IsRequired().OnDelete(DeleteBehavior.Cascade);

            // Upload metadata (copied to the flights), references to other aggregates by id.
            b.HasOne<Drone>().WithMany().HasForeignKey(x => x.DroneId).IsRequired().OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Pilot>().WithMany().HasForeignKey(x => x.PilotId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Battery>().WithMany().HasForeignKey(x => x.BatteryId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<TestSession>().WithMany().HasForeignKey(x => x.TestSessionId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<SafetyParameterSet>().WithMany().HasForeignKey(x => x.SafetyParameterSetId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Flight>(b =>
        {
            b.ToTable(Table("Flights"), GroundStationConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Notes).HasMaxLength(FlightConsts.MaxNotesLength);
            b.Property(x => x.Tags).HasMaxLength(FlightConsts.MaxTagsLength);
            b.HasIndex(x => x.Number).IsUnique();
            b.HasIndex(x => new { x.FlightLogId, x.IndexInLog }).IsUnique();
            b.HasIndex(x => x.StartTime);

            b.OwnsOne(x => x.HomePoint);
            b.Navigation(x => x.HomePoint).IsRequired();

            b.HasMany(x => x.Events).WithOne().HasForeignKey(x => x.FlightId).IsRequired().OnDelete(DeleteBehavior.Cascade);
            b.HasMany(x => x.Metrics).WithOne().HasForeignKey(x => x.FlightId).IsRequired().OnDelete(DeleteBehavior.Cascade);

            // References to other aggregates by id only, with referential integrity in the database.
            b.HasOne<Drone>().WithMany().HasForeignKey(x => x.DroneId).IsRequired().OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Pilot>().WithMany().HasForeignKey(x => x.PilotId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Battery>().WithMany().HasForeignKey(x => x.BatteryId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<TestSession>().WithMany().HasForeignKey(x => x.TestSessionId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<SafetyParameterSet>().WithMany().HasForeignKey(x => x.SafetyParameterSetId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<FlightEvent>(b =>
        {
            b.ToTable(Table("FlightEvents"), GroundStationConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Reason).HasMaxLength(FlightEventConsts.MaxReasonLength);
        });

        builder.Entity<PerformanceMetric>(b =>
        {
            b.ToTable(Table("PerformanceMetrics"), GroundStationConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Name).IsRequired().HasMaxLength(PerformanceMetricConsts.MaxNameLength);
            b.Property(x => x.Unit).IsRequired().HasMaxLength(PerformanceMetricConsts.MaxUnitLength);
            b.HasIndex(x => new { x.FlightId, x.Name });
        });

        builder.Entity<TelemetrySample>(b =>
        {
            b.ToTable(Table("TelemetrySamples"), GroundStationConsts.DbSchema);
            b.ConfigureByConvention();
            b.HasKey(x => new { x.FlightId, x.Index });
            b.HasOne<Flight>().WithMany().HasForeignKey(x => x.FlightId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
