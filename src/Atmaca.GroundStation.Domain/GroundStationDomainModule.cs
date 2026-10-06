using Microsoft.Extensions.DependencyInjection;
using System.IO;
using Atmaca.GroundStation.Data;
using Atmaca.GroundStation.Flights;
using Atmaca.GroundStation.Localization;
using Volo.Abp.Timing;
using Atmaca.GroundStation.MultiTenancy;
using System;
using Volo.Abp.Localization;
using Volo.Abp.Modularity;
using Volo.Abp.MultiTenancy;
using Volo.Abp.PermissionManagement.Identity;
using Volo.Abp.SettingManagement;
using Volo.Abp.BlobStoring;
using Volo.Abp.BlobStoring.Database;
using Volo.Abp.BlobStoring.FileSystem;
using Volo.Abp.Caching;
using Volo.Abp.OpenIddict;
using Volo.Abp.PermissionManagement.OpenIddict;
using Volo.Abp.AuditLogging;
using Volo.Abp.BackgroundJobs;
using Volo.Abp.Emailing;
using Volo.Abp.FeatureManagement;
using Volo.Abp.Identity;

namespace Atmaca.GroundStation;

[DependsOn(
    typeof(GroundStationDomainSharedModule),
    typeof(AbpAuditLoggingDomainModule),
    typeof(AbpCachingModule),
    typeof(AbpBackgroundJobsDomainModule),
    typeof(AbpFeatureManagementDomainModule),
    typeof(AbpPermissionManagementDomainIdentityModule),
    typeof(AbpPermissionManagementDomainOpenIddictModule),
    typeof(AbpSettingManagementDomainModule),
    typeof(AbpEmailingModule),
    typeof(AbpIdentityDomainModule),
    typeof(AbpOpenIddictDomainModule),
    typeof(BlobStoringDatabaseDomainModule),
    typeof(AbpBlobStoringFileSystemModule)
    )]
public class GroundStationDomainModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        Configure<AbpMultiTenancyOptions>(options =>
        {
            options.IsEnabled = MultiTenancyConsts.IsEnabled;
        });

        // Store every timestamp in UTC (INAV GNSS time is UTC); the UI converts to the user's time zone.
        Configure<AbpClockOptions>(options =>
        {
            options.Kind = DateTimeKind.Utc;
        });

        Configure<GroundStationDemoDataOptions>(
            context.Services.GetConfiguration().GetSection(GroundStationDemoDataOptions.ConfigurationSection));

        ConfigureBlobStorage(context);

        // E-mails are sent with ABP's SMTP sender as soon as an administrator has entered a server under
        // Settings › Emailing (also in development); without one nothing offers to send (PasswordResetEmail).
    }

    /// <summary>
    /// Original log files go to the file system (CLAUDE.md). Default outside the source folder, which lives in
    /// OneDrive on the development machines; "GroundStation:BlobStorage:BasePath" overrides it (Docker volume).
    /// </summary>
    private void ConfigureBlobStorage(ServiceConfigurationContext context)
    {
        var basePath = context.Services.GetConfiguration()["GroundStation:BlobStorage:BasePath"];
        if (string.IsNullOrWhiteSpace(basePath))
        {
            basePath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AtmacaGroundStation", "blobs");
        }

        Configure<AbpBlobStoringOptions>(options =>
        {
            options.Containers.Configure<FlightLogContainer>(container =>
            {
                container.UseFileSystem(fileSystem => fileSystem.BasePath = basePath);
            });
        });
    }
}
