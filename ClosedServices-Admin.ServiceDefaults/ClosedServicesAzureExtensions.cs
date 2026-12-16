using Azure.Identity;
using Azure.Monitor.OpenTelemetry.AspNetCore;
using ClosedServices_Admin_Shared.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System.Security.Cryptography.X509Certificates;

namespace Microsoft.AspNetCore.Builder;

public static class ClosedServicesAzureExtensions
{
    public static WebApplicationBuilder AddClosedServicesAzureKeyVault(this WebApplicationBuilder builder)
    {
        var keyVault = builder.Configuration
            .GetSection(ClosedServicesOptions.SectionName)
            .GetSection(KeyVaultOptions.SectionName)
            .Get<KeyVaultOptions>();

        if (string.IsNullOrWhiteSpace(keyVault?.Name))
        {
            return builder;
        }

        using var store = new X509Store(StoreName.My, StoreLocation.LocalMachine);
        store.Open(OpenFlags.ReadOnly | OpenFlags.OpenExistingOnly);

        var certificates = store.Certificates.Find(
            X509FindType.FindByThumbprint, keyVault.AzureAd.CertificateThumbprint, validOnly: false);
        if (certificates.Count != 1)
        {
            throw new InvalidOperationException(
                "ClosedServices:KeyVault:AzureAd:CertificateThumbprint must identify exactly one certificate in the LocalMachine\\My store.");
        }

        builder.Configuration.AddAzureKeyVault(
            new Uri($"https://{keyVault.Name}.vault.azure.net/"),
            new ClientCertificateCredential(keyVault.AzureAd.DirectoryId, keyVault.AzureAd.ApplicationId, certificates[0]));

        return builder;
    }

    public static WebApplicationBuilder AddClosedServicesTelemetry(this WebApplicationBuilder builder)
    {
        var applicationInsights = builder.Configuration
            .GetSection(ClosedServicesOptions.SectionName)
            .GetSection(ApplicationInsightsOptions.SectionName)
            .Get<ApplicationInsightsOptions>();

        if (!string.IsNullOrWhiteSpace(applicationInsights?.ConnectionString))
        {
            builder.Services.AddOpenTelemetry().UseAzureMonitor(options =>
            {
                options.ConnectionString = applicationInsights.ConnectionString;
            });
        }

        return builder;
    }
}
