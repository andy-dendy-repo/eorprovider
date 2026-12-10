using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.Api.Features.Admin.ProviderServices;

/// <summary>
/// Reads and replaces the set of services a provider offers. Slugs are matched like the import (seeded slugs, legacy names as
/// aliases, case-insensitive); an unknown one rejects the whole request. Shared by the admin API and the Services tab.
/// </summary>
public static class ProviderServicesHandler
{
    public static async Task<AdminResult<ProviderServiceList>> GetAsync(AppDbContext db, int id, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        if (!await db.Providers.IgnoreQueryFilters().AnyAsync(p => p.Id == id, cancellationToken))
        {
            return AdminResult.NotFound<ProviderServiceList>();
        }

        return AdminResult.Ok(await LoadAsync(db, id, cancellationToken));
    }

    public static async Task<AdminResult<ProviderServiceList>> SetAsync(
        AppDbContext db,
        IOutputCacheStore outputCache,
        TimeProvider clock,
        int id,
        ServicesInput? input,
        CancellationToken cancellationToken)
    {
        var provider = await AdminWrites.FindProviderAsync(db, id, cancellationToken);
        if (provider is null)
        {
            return AdminResult.NotFound<ProviderServiceList>();
        }

        if (input?.Services is not { } values)
        {
            return AdminResult.Invalid<ProviderServiceList>("services", "Required: a list of service slugs ([] removes all).");
        }

        var errors = new AdminErrors();
        var slugs = new List<string>();
        for (var i = 0; i < values.Count; i++)
        {
            if (ServiceSeed.Resolve(values[i]) is not { } slug)
            {
                errors.Add($"services[{i}]", $"Use one of: {string.Join(", ", ServiceSeed.Slugs)}.");
            }
            else if (!slugs.Contains(slug))
            {
                slugs.Add(slug);
            }
        }

        if (errors.Any)
        {
            return AdminResult.Invalid<ProviderServiceList>(errors.Result);
        }

        var serviceIds = await db.Services.Where(s => slugs.Contains(s.Slug)).Select(s => s.Id).ToListAsync(cancellationToken);
        var links = await db.ProviderServices.IgnoreQueryFilters().Where(ps => ps.ProviderId == id).ToListAsync(cancellationToken);
        db.ProviderServices.RemoveRange(links.Where(ps => !serviceIds.Contains(ps.ServiceId)));
        foreach (var serviceId in serviceIds.Where(serviceId => !links.Exists(ps => ps.ServiceId == serviceId)))
        {
            db.ProviderServices.Add(new ProviderService { ProviderId = id, ServiceId = serviceId });
        }

        await AdminWrites.SaveAsync(db, provider, outputCache, clock, cancellationToken);
        return AdminResult.Ok(await LoadAsync(db, id, cancellationToken));
    }

    /// <summary>Every service, in display order (the checkboxes of the Services tab).</summary>
    public static async Task<IReadOnlyList<ServiceChoice>> ChoicesAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        return await db.Services.AsNoTracking()
            .OrderBy(s => s.SortOrder)
            .Select(s => new ServiceChoice(s.Slug, s.Name))
            .ToListAsync(cancellationToken);
    }

    private static async Task<ProviderServiceList> LoadAsync(AppDbContext db, int id, CancellationToken cancellationToken) =>
        new(id, await db.ProviderServices.IgnoreQueryFilters().AsNoTracking()
            .Where(ps => ps.ProviderId == id)
            .OrderBy(ps => ps.Service!.SortOrder)
            .Select(ps => ps.Service!.Slug)
            .ToListAsync(cancellationToken));
}
