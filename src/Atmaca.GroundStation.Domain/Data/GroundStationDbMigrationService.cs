using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Atmaca.GroundStation.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Volo.Abp.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Identity;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Uow;
using Atmaca.GroundStation.MultiTenancy;
using static Microsoft.AspNetCore.Identity.AbpIdentityResultExtensions;

namespace Atmaca.GroundStation.Data;

public class GroundStationDbMigrationService : ITransientDependency
{
    /// <summary>
    /// Initial password of the admin account and of the demo accounts (Docker: INITIAL_PASSWORD in .env). Without it
    /// ABP's well-known default is used, which is acceptable on a development machine only.
    /// </summary>
    public const string InitialPasswordConfigurationKey = "GroundStation:InitialPassword";

    public ILogger<GroundStationDbMigrationService> Logger { get; set; }

    private readonly IDataSeeder _dataSeeder;
    private readonly IEnumerable<IGroundStationDbSchemaMigrator> _dbSchemaMigrators;
    private readonly ICurrentTenant _currentTenant;
    private readonly IConfiguration _configuration;
    private readonly IdentityUserManager _userManager;
    private readonly IUnitOfWorkManager _unitOfWorkManager;

    public GroundStationDbMigrationService(
        IDataSeeder dataSeeder,
        ICurrentTenant currentTenant,
        IEnumerable<IGroundStationDbSchemaMigrator> dbSchemaMigrators,
        IConfiguration configuration,
        IdentityUserManager userManager,
        IUnitOfWorkManager unitOfWorkManager)
    {
        _dataSeeder = dataSeeder;
        _currentTenant = currentTenant;
        _dbSchemaMigrators = dbSchemaMigrators;
        _configuration = configuration;
        _userManager = userManager;
        _unitOfWorkManager = unitOfWorkManager;

        Logger = NullLogger<GroundStationDbMigrationService>.Instance;
    }

    public async Task MigrateAsync()
    {
        var initialMigrationAdded = AddInitialMigrationIfNotExist();

        if (initialMigrationAdded)
        {
            return;
        }

        Logger.LogInformation("Started database migrations...");

        await MigrateDatabaseSchemaAsync();
        await SeedDataAsync();

        Logger.LogInformation($"Successfully completed host database migrations.");

        Logger.LogInformation("You can safely end this process...");
    }

    private async Task MigrateDatabaseSchemaAsync()
    {
        foreach (var migrator in _dbSchemaMigrators)
        {
            await migrator.MigrateAsync();
        }
    }

    private async Task SeedDataAsync()
    {
        var initialPassword = _configuration[InitialPasswordConfigurationKey];
        if (string.IsNullOrWhiteSpace(initialPassword))
        {
            initialPassword = GroundStationConsts.AdminPasswordDefaultValue;
        }

        var adminExisted = await FindAdminAsync() != null;

        // The demo accounts take the same initial password from the context (GroundStationDataSeedContributor).
        await _dataSeeder.SeedAsync(new DataSeedContext()
            .WithProperty(IdentityDataSeedContributor.AdminEmailPropertyName,
                GroundStationConsts.AdminEmailDefaultValue)
            .WithProperty(IdentityDataSeedContributor.AdminPasswordPropertyName,
                initialPassword)
        );

        if (!adminExisted)
        {
            await MarkAdminPasswordAsTemporaryAsync();
        }
    }

    private async Task<IdentityUser?> FindAdminAsync()
    {
        using var uow = _unitOfWorkManager.Begin(requiresNew: true);
        var admin = await _userManager.FindByNameAsync(IdentityDataSeedContributor.AdminUserNameDefaultValue);
        await uow.CompleteAsync();
        return admin;
    }

    /// <summary>The initial password is known to whoever installed the system: a new admin must change it (UC-15).</summary>
    private async Task MarkAdminPasswordAsTemporaryAsync()
    {
        using var uow = _unitOfWorkManager.Begin(requiresNew: true);
        var admin = await _userManager.FindByNameAsync(IdentityDataSeedContributor.AdminUserNameDefaultValue);
        if (admin != null)
        {
            admin.MarkPasswordAsTemporary();
            (await _userManager.UpdateAsync(admin)).CheckErrors();
            Logger.LogInformation("Created the admin account; its password must be changed at the first login.");
        }

        await uow.CompleteAsync();
    }

    private bool AddInitialMigrationIfNotExist()
    {
        try
        {
            if (!DbMigrationsProjectExists())
            {
                return false;
            }
        }
        catch (Exception)
        {
            return false;
        }

        try
        {
            if (!MigrationsFolderExists())
            {
                AddInitialMigration();
                return true;
            }
            else
            {
                return false;
            }
        }
        catch (Exception e)
        {
            Logger.LogWarning("Couldn't determinate if any migrations exist : " + e.Message);
            return false;
        }
    }

    private bool DbMigrationsProjectExists()
    {
        var dbMigrationsProjectFolder = GetEntityFrameworkCoreProjectFolderPath();

        return dbMigrationsProjectFolder != null;
    }

    private bool MigrationsFolderExists()
    {
        var dbMigrationsProjectFolder = GetEntityFrameworkCoreProjectFolderPath();

        return dbMigrationsProjectFolder != null && Directory.Exists(Path.Combine(dbMigrationsProjectFolder, "Migrations"));
    }

    private void AddInitialMigration()
    {
        Logger.LogInformation("Creating initial migration...");

        string argumentPrefix;
        string fileName;

        if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX) || RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
        {
            argumentPrefix = "-c";
            fileName = "/bin/bash";
        }
        else
        {
            argumentPrefix = "/C";
            fileName = "cmd.exe";
        }

        var procStartInfo = new ProcessStartInfo(fileName,
            $"{argumentPrefix} \"abp create-migration-and-run-migrator \"{GetEntityFrameworkCoreProjectFolderPath()}\"\""
        );

        try
        {
            Process.Start(procStartInfo);
        }
        catch (Exception)
        {
            throw new Exception("Couldn't run ABP CLI...");
        }
    }

    private string? GetEntityFrameworkCoreProjectFolderPath()
    {
        var slnDirectoryPath = GetSolutionDirectoryPath();

        if (slnDirectoryPath == null)
        {
            throw new Exception("Solution folder not found!");
        }

        var srcDirectoryPath = Path.Combine(slnDirectoryPath, "src");

        return Directory.GetDirectories(srcDirectoryPath)
            .FirstOrDefault(d => d.EndsWith(".EntityFrameworkCore"));
    }

    private string? GetSolutionDirectoryPath()
    {
        var currentDirectory = new DirectoryInfo(Directory.GetCurrentDirectory());

        while (currentDirectory != null && Directory.GetParent(currentDirectory.FullName) != null)
        {
            currentDirectory = Directory.GetParent(currentDirectory.FullName);

            if (currentDirectory != null && Directory.GetFiles(currentDirectory.FullName).FirstOrDefault(f => f.EndsWith(".sln") || f.EndsWith(".slnx")) != null)
            {
                return currentDirectory.FullName;
            }
        }

        return null;
    }
}
