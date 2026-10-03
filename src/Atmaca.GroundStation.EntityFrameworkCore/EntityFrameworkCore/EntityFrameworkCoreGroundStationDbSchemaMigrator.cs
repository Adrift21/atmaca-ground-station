using System;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Atmaca.GroundStation.Data;
using Volo.Abp.DependencyInjection;

namespace Atmaca.GroundStation.EntityFrameworkCore;

public class EntityFrameworkCoreGroundStationDbSchemaMigrator
    : IGroundStationDbSchemaMigrator, ITransientDependency
{
    private readonly IServiceProvider _serviceProvider;

    public EntityFrameworkCoreGroundStationDbSchemaMigrator(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
    }

    public async Task MigrateAsync()
    {
        /* We intentionally resolving the GroundStationDbContext
         * from IServiceProvider (instead of directly injecting it)
         * to properly get the connection string of the current tenant in the
         * current scope.
         */

        await _serviceProvider
            .GetRequiredService<GroundStationDbContext>()
            .Database
            .MigrateAsync();
    }
}
