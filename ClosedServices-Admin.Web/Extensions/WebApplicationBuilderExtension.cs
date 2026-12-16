using ClosedServices_Admin_Shared.Options;

#pragma warning disable IDE0130 // Namespace does not match folder structure
namespace Microsoft.AspNetCore.Builder;
#pragma warning restore IDE0130 // Namespace does not match folder structure

internal static class WebApplicationBuilderExtension
{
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

        builder.Services
            .Configure<ClosedServicesOptions>(sectionClosedServices)
            .Configure<ApplicationInsightsOptions>(sectionApplicationInsights)
            .Configure<KeyVaultOptions>(sectionKeyVault)
            .Configure<ThemeOptions>(sectionTheme)
            .Configure<NetworkingOptions>(sectionNetworking);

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
}
