using ClosedServices_Admin_Shared.Options;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System.Net;

namespace Microsoft.AspNetCore.Builder;

public static class ClosedServicesNetworkingExtensions
{
    public static WebApplicationBuilder AddClosedServicesNetworking(this WebApplicationBuilder builder)
    {
        var networking = builder.Configuration
            .GetSection(ClosedServicesOptions.SectionName)
            .GetSection(NetworkingOptions.SectionName)
            .Get<NetworkingOptions>();

        if (networking?.UseForwardedHeadersMiddleware == true)
        {
            builder.Services.Configure<ForwardedHeadersOptions>(options =>
            {
                options.ForwardedHeaders = ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedFor;

                if (networking.KnownProxies is not null)
                {
                    foreach (var proxy in networking.KnownProxies)
                    {
                        if (IPAddress.TryParse(proxy, out var address))
                        {
                            options.KnownProxies.Add(address);
                        }
                    }
                }
            });
        }

        return builder;
    }
}
