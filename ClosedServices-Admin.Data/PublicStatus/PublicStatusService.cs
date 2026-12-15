using ClosedServices_Admin.Data.Enums;
using ClosedServices_Admin.Data.Services;
using Microsoft.EntityFrameworkCore;
using NodaTime;

namespace ClosedServices_Admin.Data.PublicStatus;

public sealed class PublicStatusService(
    IDbContextFactory<ApplicationDbContext> contextFactory,
    IServiceStatusService statusService,
    IServiceOperatingHoursService operatingHoursService,
    IClock clock) : IPublicStatusService
{
    public async Task<PublicStatusResult> GetStatusAsync(PublicStatusFilter filter, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        if (string.IsNullOrWhiteSpace(filter.ServiceType) && !filter.ServiceId.HasValue)
        {
            throw new ArgumentException("At least one service filter is required.", nameof(filter));
        }

        var now = clock.GetCurrentInstant();
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        Guid? serviceTypeId = null;
        if (filter.ServiceType is not null)
        {
            var normalisedName = filter.ServiceType.Trim().ToLowerInvariant();
            serviceTypeId = await context.ServiceTypes.AsNoTracking()
                .Where(type => type.Name.ToLower() == normalisedName)
                .Select(type => (Guid?)type.Id)
                .FirstOrDefaultAsync(cancellationToken);
            if (!serviceTypeId.HasValue)
            {
                return new PublicStatusResult(null, "Service type not found.");
            }
        }

        var query = context.Services.AsNoTracking().Where(service => service.IsActive);
        if (serviceTypeId.HasValue)
        {
            query = query.Where(service => service.ServiceTypeId == serviceTypeId.Value);
        }
        if (filter.ServiceId.HasValue)
        {
            query = query.Where(service => service.Id == filter.ServiceId.Value);
        }
        var services = await query
            .Select(service => new { service.Id, service.Name, ServiceType = service.ServiceType!.Name })
            .ToListAsync(cancellationToken);

        if (filter.ServiceId.HasValue && services.Count == 0)
        {
            return new PublicStatusResult(null, "Active service not found for the supplied filters.");
        }

        var overviews = await statusService.GetStatusOverviews(
            services.Select(service => service.Id).ToArray(), now, cancellationToken);
        var reasonIds = overviews.Where(overview => overview.CurrentStatus.ClosureReason.HasValue)
            .Select(overview => overview.CurrentStatus.ClosureReason!.Value).Distinct().ToArray();
        var reasons = reasonIds.Length == 0
            ? new Dictionary<Guid, string>()
            : await context.ClosureReasons.AsNoTracking().Where(reason => reasonIds.Contains(reason.Id))
                .ToDictionaryAsync(reason => reason.Id, reason => reason.Name, cancellationToken);
        var overviewById = overviews.ToDictionary(overview => overview.Service.Id);

        var results = services.OrderBy(service => service.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(service => service.Id)
            .Where(service => overviewById.ContainsKey(service.Id))
            .Select(service =>
            {
                var overview = overviewById[service.Id];
                var current = overview.CurrentStatus;

                // An active override takes precedence. Otherwise, before today's opening,
                // a closure starting exactly at opening can be shown early.
                ServiceStatusUpdateSummary? preOpeningClosure = null;
                if (!current.IsOverride)
                {
                    var operatingHours = operatingHoursService.Evaluate(overview.Service, now);
                    if (operatingHours?.IsBeforeTodayOpening == true && operatingHours.TodayPeriod is { } todayPeriod)
                    {
                        // Updates with the same start are ordered newest first. Skip NoDisruption
                        // before picking an update, so an older closure can still be selected.
                        preOpeningClosure = overview.UpcomingStatuses.FirstOrDefault(update =>
                            update.EffectiveFrom == todayPeriod.OpenInstant &&
                            update.ClosureState != ClosureState.NoDisruption);
                    }
                }

                // Keep the resolved status unless a closure is shown early. The default status
                // has no closure details; those come from either the early closure or an active override.
                PublicClosure? currentClosure = null;
                var publicStatus = current.ClosureState;
                if (preOpeningClosure is not null)
                {
                    publicStatus = preOpeningClosure.ClosureState;
                    currentClosure = ToPublicClosure(preOpeningClosure);
                }
                else if (current.IsOverride && current.EffectiveFrom.HasValue)
                {
                    var reason = current.ClosureReason.HasValue
                        ? reasons.GetValueOrDefault(current.ClosureReason.Value)
                        : null;
                    currentClosure = new PublicClosure(
                        ToPublicStatus(current.ClosureState),
                        current.EffectiveFrom.Value.ToDateTimeOffset(),
                        current.EffectiveTo?.ToDateTimeOffset(),
                        reason,
                        current.Message);
                }

                // Keep the remaining updates in their original order, but don't list a closure
                // as upcoming if it is already shown as current.
                var upcoming = overview.UpcomingStatuses
                    .Where(update => preOpeningClosure is null || update.Id != preOpeningClosure.Id)
                    .Select(ToPublicClosure)
                    .ToArray();

                return new PublicServiceStatus(service.Id, service.Name, service.ServiceType,
                    ToPublicStatus(publicStatus), currentClosure, upcoming);
            }).ToArray();

        if (filter.ServiceId.HasValue && results.Length == 0)
        {
            return new PublicStatusResult(null, "Active service not found for the supplied filters.");
        }
        return new PublicStatusResult(new PublicStatusSnapshot(now.ToDateTimeOffset(), results), null);
    }

    private static PublicClosure ToPublicClosure(ServiceStatusUpdateSummary update) => new(
        ToPublicStatus(update.ClosureState),
        update.EffectiveFrom.ToDateTimeOffset(),
        update.EffectiveTo?.ToDateTimeOffset(),
        update.ClosureReason?.Name,
        update.Message);

    private static string ToPublicStatus(ClosureState state) => state switch
    {
        ClosureState.NoDisruption => "noDisruption",
        ClosureState.Closed => "closed",
        ClosureState.PartiallyClosed => "partiallyClosed",
        _ => throw new ArgumentOutOfRangeException(nameof(state), state, "Unknown closure state.")
    };
}
