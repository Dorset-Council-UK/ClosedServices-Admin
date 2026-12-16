using ClosedServices_Admin.Api.Endpoints;
using ClosedServices_Admin.Data;
using ClosedServices_Admin.Data.PublicStatus;
using ClosedServices_Admin_Shared.Options;

var builder = WebApplication.CreateBuilder(args);
builder.AddClosedServicesAzureKeyVault();
builder.AddServiceDefaults();
builder.AddClosedServicesTelemetry();
builder.AddClosedServicesNetworking();
builder.AddClosedServicesDatabase();
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services.AddPublicStatusQueries();
builder.Services.AddPublicStatusRateLimiting(builder.Configuration);

var app = builder.Build();
app.UseForwardedHeaders();
app.UsePathBase(ClosedServicesOptions.NormalisePathBase(builder.Configuration["ClosedServices:PathBase"]));
app.Use(async (context, next) =>
{
    context.Response.OnStarting(() =>
    {
        context.Response.Headers.CacheControl = "no-store";
        context.Response.Headers["X-Content-Type-Options"] = "nosniff";
        context.Response.Headers["Content-Security-Policy"] = "default-src 'none'; frame-ancestors 'none'";
        return Task.CompletedTask;
    });
    await next(context);
});
app.UseExceptionHandler(handler => handler.Run(context => Results.Problem(
    statusCode: StatusCodes.Status500InternalServerError,
    title: "Service status is temporarily unavailable.").ExecuteAsync(context)));
app.UseStatusCodePages(context => Results.Problem(statusCode: context.HttpContext.Response.StatusCode)
    .ExecuteAsync(context.HttpContext));
if (builder.Configuration.GetValue<bool>("ClosedServices:UseHttpsRedirection"))
{
    app.UseHttpsRedirection();
}
app.UseRouting();
app.UseRateLimiter();
app.MapOpenApi();
app.MapDefaultEndpoints();
app.MapPublicStatusEndpoints();
app.Run();

namespace ClosedServices_Admin.Api
{
    public sealed class ApiAssemblyMarker;
}
