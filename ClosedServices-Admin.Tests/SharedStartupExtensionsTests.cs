using ClosedServices_Admin.Data;
using ClosedServices_Admin_Shared.Options;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using System.Net;

namespace ClosedServices_Admin.Tests;

public class SharedStartupExtensionsTests
{
    [Fact]
    public void AddClosedServicesNetworking_ConfiguresForwardedHeadersAndKnownProxies()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ClosedServices:Networking:UseForwardedHeadersMiddleware"] = "true",
            ["ClosedServices:Networking:KnownProxies:0"] = "127.0.0.1",
            ["ClosedServices:Networking:KnownProxies:1"] = "not-an-ip"
        });

        builder.AddClosedServicesNetworking();

        using var services = builder.Services.BuildServiceProvider();
        var options = services.GetRequiredService<IOptions<ForwardedHeadersOptions>>().Value;
        Assert.Equal(ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedFor, options.ForwardedHeaders);
        Assert.Contains(IPAddress.Loopback, options.KnownProxies);
        Assert.Equal(2, options.KnownProxies.Count);
    }

    [Fact]
    public async Task AddClosedServicesDatabase_BindsOptionsAndRegistersContextFactory()
    {
        const string connectionString = "Host=localhost;Database=closedservices";
        var builder = WebApplication.CreateBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            [$"ConnectionStrings:{ClosedServicesOptions.ConnectionStringName}"] = connectionString,
            ["ClosedServices:Database:Schema"] = "test_schema"
        });

        builder.AddClosedServicesDatabase();

        await using var app = builder.Build();
        Assert.Equal("test_schema", app.Services.GetRequiredService<IOptions<DatabaseOptions>>().Value.Schema);
        var factory = app.Services.GetRequiredService<IDbContextFactory<ApplicationDbContext>>();
        await using var context = await factory.CreateDbContextAsync();
        Assert.Equal(connectionString, context.Database.GetConnectionString());
    }
}
