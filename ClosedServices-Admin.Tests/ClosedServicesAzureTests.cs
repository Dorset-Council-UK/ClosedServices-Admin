using Azure.Monitor.OpenTelemetry.AspNetCore;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace ClosedServices_Admin.Tests;

public class ClosedServicesAzureTests
{
    [Fact]
    public void BlankAzureSettings_DoNotAddVaultProviderOrRegisterTelemetry()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ClosedServices:KeyVault:Name"] = "",
            ["ClosedServices:ApplicationInsights:ConnectionString"] = " "
        });
        var sourceCount = builder.Configuration.Sources.Count;
        var serviceCount = builder.Services.Count;

        builder.AddClosedServicesAzureKeyVault().AddClosedServicesTelemetry();

        Assert.Equal(sourceCount, builder.Configuration.Sources.Count);
        Assert.Equal(serviceCount, builder.Services.Count);
    }

    [Fact]
    public async Task Telemetry_UsesConnectionStringFromEffectiveConfiguration()
    {
        const string connectionString = "InstrumentationKey=00000000-0000-0000-0000-000000000001";
        var builder = WebApplication.CreateBuilder();
        builder.Configuration["ClosedServices:ApplicationInsights:ConnectionString"] = "";
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ClosedServices:ApplicationInsights:ConnectionString"] = connectionString
        });

        builder.AddClosedServicesTelemetry();

        await using var app = builder.Build();
        Assert.Equal(connectionString, app.Services.GetRequiredService<IOptions<AzureMonitorOptions>>().Value.ConnectionString);
    }
}
