using System;
using System.IO;
using Atmaca.GroundStation.Flights;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Volo.Abp;
using Volo.Abp.BlobStoring;
using Volo.Abp.BlobStoring.FileSystem;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore.Sqlite;
using Volo.Abp.FeatureManagement;
using Volo.Abp.Modularity;
using Volo.Abp.PermissionManagement;
using Volo.Abp.SettingManagement;
using Volo.Abp.Uow;

namespace Atmaca.GroundStation.EntityFrameworkCore;

[DependsOn(
    typeof(GroundStationApplicationTestModule),
    typeof(GroundStationEntityFrameworkCoreModule),
    typeof(AbpEntityFrameworkCoreSqliteModule)
)]
public class GroundStationEntityFrameworkCoreTestModule : AbpModule
{
    private SqliteConnection? _sqliteConnection;
    private readonly string _blobPath = Path.Combine(Path.GetTempPath(), "atmaca-tests", Guid.NewGuid().ToString("N"));

    public override void PreConfigureServices(ServiceConfigurationContext context)
    {
        PreConfigure<AbpSqliteOptions>(x => x.BusyTimeout = null);
    }

    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        Configure<FeatureManagementOptions>(options =>
        {
            options.SaveStaticFeaturesToDatabase = false;
            options.IsDynamicFeatureStoreEnabled = false;
        });
        Configure<PermissionManagementOptions>(options =>
        {
            options.SaveStaticPermissionsToDatabase = false;
            options.IsDynamicPermissionStoreEnabled = false;
        });
        // Like features and permissions: otherwise ABP saves the static settings in a background task (Task.Run, with
        // retries) on the single in-memory SQLite connection, concurrently with the seeder and the tests, and the
        // connection is not thread-safe (intermittent failures, e.g. in SqliteConnection.Close() at shutdown).
        Configure<SettingManagementOptions>(options =>
        {
            options.SaveStaticSettingsToDatabase = false;
            options.IsDynamicSettingStoreEnabled = false;
        });
        context.Services.AddAlwaysDisableUnitOfWorkTransaction();

        ConfigureInMemorySqlite(context.Services);

        // Original log files of the tests go to a temporary folder (one per test application).
        Configure<AbpBlobStoringOptions>(options =>
        {
            options.Containers.Configure<FlightLogContainer>(container =>
                container.UseFileSystem(fileSystem => fileSystem.BasePath = _blobPath));
        });

    }

    private void ConfigureInMemorySqlite(IServiceCollection services)
    {
        _sqliteConnection = CreateDatabaseAndGetConnection();

        services.Configure<AbpDbContextOptions>(options =>
        {
            options.Configure(context =>
            {
                context.DbContextOptions.UseSqlite(_sqliteConnection);
            });
        });
    }

    public override void OnApplicationShutdown(ApplicationShutdownContext context)
    {
        _sqliteConnection?.Dispose();
        try
        {
            if (Directory.Exists(_blobPath))
            {
                Directory.Delete(_blobPath, recursive: true);
            }
        }
        catch (IOException)
        {
            // A file still open by a failing test; the folder is in %TEMP% and can stay.
        }
    }

    private static SqliteConnection CreateDatabaseAndGetConnection()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();

        var options = new DbContextOptionsBuilder<GroundStationDbContext>()
            .UseSqlite(connection)
            .Options;

        using (var context = new GroundStationDbContext(options))
        {
            context.GetService<IRelationalDatabaseCreator>().CreateTables();
        }

        return connection;
    }
}
