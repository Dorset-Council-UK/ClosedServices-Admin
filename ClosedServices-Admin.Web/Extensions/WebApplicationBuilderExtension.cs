using ClosedServices_Admin.Data;
using ClosedServices_Admin.Data.Enums;
using ClosedServices_Admin_Shared.Options;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using System.Net;
using Npgsql;

#pragma warning disable IDE0130 // Namespace does not match folder structure
namespace Microsoft.AspNetCore.Builder;
#pragma warning restore IDE0130 // Namespace does not match folder structure

internal static class WebApplicationBuilderExtension
{
    /// <summary>
    /// Add resilience to the HttpClient
    /// </summary>
    internal static WebApplicationBuilder AddClosedServicesNetworking(this WebApplicationBuilder builder)
    {
        //add optional forwarded headers middleware handler
        var section = builder.Configuration
            .GetSection(ClosedServicesOptions.SectionName)
            .GetSection(NetworkingOptions.SectionName);
        var networkingOptions = section.Get<NetworkingOptions>();

        if(networkingOptions is not null && networkingOptions.UseForwardedHeadersMiddleware)
        {
            builder.Services.Configure<ForwardedHeadersOptions>(options =>
            {
                options.ForwardedHeaders = ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedFor;

                if (networkingOptions.KnownProxies is not null)
                {
                    foreach (var proxy in networkingOptions.KnownProxies)
                    {
                        if (IPAddress.TryParse(proxy, out var ipAddress))
                        {
                            options.KnownProxies.Add(ipAddress);
                        }
                    }
                }
            });
        }
        

        return builder;
    }

    /// <summary>
    /// Add all the Closed Services options
    /// </summary>
    internal static WebApplicationBuilder AddClosedServicesOptions(this WebApplicationBuilder builder)
    {
        var sectionClosedServices = builder.Configuration.GetSection(ClosedServicesOptions.SectionName);
        var sectionApplicationInsights = sectionClosedServices.GetSection(ApplicationInsightsOptions.SectionName);
        var sectionKeyVault = sectionClosedServices.GetSection(KeyVaultOptions.SectionName);
        var sectionTheme = sectionClosedServices.GetSection(ThemeOptions.SectionName);
        var sectionNetworking = sectionClosedServices.GetSection(NetworkingOptions.SectionName);
        var sectionDatabase = sectionClosedServices.GetSection(DatabaseOptions.SectionName);

        builder.Services
            .Configure<ClosedServicesOptions>(sectionClosedServices)
            .Configure<ApplicationInsightsOptions>(sectionApplicationInsights)
            .Configure<KeyVaultOptions>(sectionKeyVault)
            .Configure<ThemeOptions>(sectionTheme)
            .Configure<NetworkingOptions>(sectionNetworking)
            .Configure<DatabaseOptions>(sectionDatabase);

        // Normalise PathBase once, centrally, so every consumer (UsePathBase, cookie paths,
        // redirect URIs, the <base href> tag, etc.) sees the same convention: "" for root,
        // or "/segment" (leading slash, no trailing slash) for a sub-path. This removes the
        // need for ad-hoc Trim('/') calls scattered throughout the codebase.
        builder.Services.PostConfigure<ClosedServicesOptions>(options =>
        {
            options.PathBase = ClosedServicesOptions.NormalisePathBase(options.PathBase);
        });

        return builder;
    }

    /// <summary>
    /// Add the Closed Services database
    /// </summary>
    internal static WebApplicationBuilder AddClosedServicesDatabase(this WebApplicationBuilder builder)
    {
        var connectionString = builder.Configuration.GetConnectionString(ClosedServicesOptions.ConnectionStringName);

        var databaseOptions = builder.Configuration
            .GetSection(ClosedServicesOptions.SectionName)
            .GetSection(DatabaseOptions.SectionName)
            .Get<DatabaseOptions>();

        builder.Services.AddDbContextFactory<ApplicationDbContext>(options =>
        {
            options.UseNpgsql(connectionString, x =>
            {
                x.MigrationsHistoryTable("__EFMigrationsHistory", databaseOptions?.Schema);
                x.UseNodaTime();
                x.UseNetTopologySuite();
                x.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery);
            })
            .UseSnakeCaseNamingConvention();

            options.EnableSensitiveDataLogging(builder.Environment.IsDevelopment());
        });
        builder.EnrichNpgsqlDbContext<ApplicationDbContext>();

        return builder;
    }
}
