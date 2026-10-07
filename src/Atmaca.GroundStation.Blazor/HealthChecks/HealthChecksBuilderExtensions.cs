using System;
using HealthChecks.UI.Client;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Atmaca.GroundStation.Blazor.HealthChecks;

public static class HealthChecksBuilderExtensions
{
    /// <summary>
    /// /health-status for monitoring and the deployment checks. With <paramref name="withDetails"/> (development only)
    /// it answers with the JSON of every check and the HealthChecks UI is available at /health-ui; otherwise only
    /// "Healthy", "Degraded" or "Unhealthy" is reported, because the endpoint is reachable without login and the
    /// details (checks, database state, timings) are internal information of the server.
    /// </summary>
    public static void AddGroundStationHealthChecks(this IServiceCollection services, bool withDetails)
    {
        var healthChecksBuilder = services.AddHealthChecks();
        healthChecksBuilder.AddCheck<GroundStationDatabaseCheck>("GroundStation DbContext Check", tags: new string[] { "database" });

        services.ConfigureHealthCheckEndpoint("/health-status", withDetails);

        if (!withDetails)
        {
            return;
        }

        var configuration = services.GetConfiguration();
        var healthCheckUrl = configuration["App:HealthCheckUrl"];

        if (string.IsNullOrEmpty(healthCheckUrl))
        {
            healthCheckUrl = "/health-status";
        }

        var healthChecksUiBuilder = services.AddHealthChecksUI(settings =>
        {
            settings.AddHealthCheckEndpoint("GroundStation Health Status", configuration["App:HealthUiCheckUrl"] ?? healthCheckUrl);
        });

        // Set your HealthCheck UI Storage here
        healthChecksUiBuilder.AddInMemoryStorage();

        services.MapHealthChecksUiEndpoints(options =>
        {
            options.UIPath = "/health-ui";
            options.ApiPath = "/health-api";
        });
    }

    private static IServiceCollection ConfigureHealthCheckEndpoint(this IServiceCollection services, string path,
        bool withDetails)
    {
        services.Configure<AbpEndpointRouterOptions>(options =>
        {
            options.EndpointConfigureActions.Add(endpointContext =>
            {
                var healthCheckOptions = new HealthCheckOptions
                {
                    Predicate = _ => true,
                    AllowCachingResponses = false,
                };
                if (withDetails)
                {
                    healthCheckOptions.ResponseWriter = UIResponseWriter.WriteHealthCheckUIResponse;
                }

                endpointContext.Endpoints.MapHealthChecks(new PathString(path.EnsureStartsWith('/')), healthCheckOptions);
            });
        });

        return services;
    }

    private static IServiceCollection MapHealthChecksUiEndpoints(this IServiceCollection services, Action<global::HealthChecks.UI.Configuration.Options>? setupOption = null)
    {
        services.Configure<AbpEndpointRouterOptions>(routerOptions =>
        {
            routerOptions.EndpointConfigureActions.Add(endpointContext =>
            {
                endpointContext.Endpoints.MapHealthChecksUI(setupOption);
            });
        });

        return services;
    }
}
