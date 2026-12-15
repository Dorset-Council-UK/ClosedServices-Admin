using ClosedServices_Admin.Data.PublicStatus;
using Microsoft.AspNetCore.Mvc;
using System.ComponentModel;

namespace ClosedServices_Admin.Api.Endpoints;

public static class PublicStatusEndpoints
{
    public static IEndpointRouteBuilder MapPublicStatusEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1").AllowAnonymous()
            .RequireRateLimiting(PublicStatusRateLimitingExtensions.PolicyName);
        group.MapGet("/services/status", (HttpContext context, IPublicStatusService service,
            [FromQuery(Name = "ServiceType"), Description("Filter services by service type.")] string? serviceType,
            [FromQuery(Name = "ServiceID"), Description("Filter services by service ID.")] string? serviceId,
            CancellationToken cancellationToken) => GetStatusAsync(context, service, cancellationToken))
            .WithName("GetServiceStatuses")
            .WithTags("Public status")
            .WithSummary("Get public status for services")
            .WithDescription("Returns public status for services matching the supplied ServiceType and/or ServiceID filters. At least one filter is required.")
            .Produces<PublicStatusSnapshot>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status500InternalServerError);
        group.MapGet("/services/{serviceId}/status", (string serviceId, HttpContext context,
            IPublicStatusService service,
            [FromQuery(Name = "ServiceType"), Description("Optionally filter by service type.")] string? serviceType,
            [FromQuery(Name = "ServiceID"), Description("If supplied, must match the service ID in the path.")] string? requestedServiceId,
            CancellationToken cancellationToken) => GetStatusAsync(context, service, cancellationToken, serviceId))
            .WithName("GetServiceStatus")
            .WithTags("Public status")
            .WithSummary("Get public status for one service")
            .WithDescription("Returns public status for the service identified by the serviceId path parameter.")
            .Produces<PublicServiceStatusResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status500InternalServerError);
        return endpoints;
    }

    private static async Task<IResult> GetStatusAsync(HttpContext context, IPublicStatusService service,
        CancellationToken cancellationToken, string? serviceId = null)
    {
        var parameters = context.Request.Query.Select(pair => new KeyValuePair<string, string[]>(
            pair.Key, pair.Value.Select(value => value ?? string.Empty).ToArray()));
        if (!PublicStatusRequest.TryParse(parameters, out var request, out var error, serviceId))
        {
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid service filters.", detail: error);
        }
        var result = await service.GetStatusAsync(request!.Filter, cancellationToken);
        if (result.Snapshot is null)
        {
            return Results.Problem(statusCode: StatusCodes.Status404NotFound, title: "Service status not found.",
                detail: result.NotFoundReason);
        }
        if (serviceId is not null)
        {
            return Results.Ok(new PublicServiceStatusResponse(result.Snapshot.GeneratedAt, result.Snapshot.Services.Single()));
        }
        return Results.Ok(result.Snapshot);
    }
}
