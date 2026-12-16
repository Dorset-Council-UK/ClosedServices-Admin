using ClosedServices_Admin_Shared.Options;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;

namespace ClosedServices_Admin.Data;

public static class ApplicationDbContextRegistrationExtensions
{
    public static WebApplicationBuilder AddClosedServicesDatabase(
        this WebApplicationBuilder builder,
        bool enableSensitiveDataLogging = false)
    {
        var section = builder.Configuration
            .GetSection(ClosedServicesOptions.SectionName)
            .GetSection(DatabaseOptions.SectionName);
        var databaseOptions = section.Get<DatabaseOptions>();

        builder.Services.Configure<DatabaseOptions>(section);
        builder.Services.AddDbContextFactory<ApplicationDbContext>(options =>
        {
            options.UseNpgsql(
                builder.Configuration.GetConnectionString(ClosedServicesOptions.ConnectionStringName),
                postgres =>
                {
                    postgres.MigrationsHistoryTable("__EFMigrationsHistory", databaseOptions?.Schema);
                    postgres.UseNodaTime();
                    postgres.UseNetTopologySuite();
                    postgres.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery);
                })
                .UseSnakeCaseNamingConvention();

            options.EnableSensitiveDataLogging(enableSensitiveDataLogging);
        });
        builder.EnrichNpgsqlDbContext<ApplicationDbContext>();

        return builder;
    }
}
