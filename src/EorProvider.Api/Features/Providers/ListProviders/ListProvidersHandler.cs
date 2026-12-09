using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.Api.Features.Providers.ListProviders;

/// <summary>
/// Runs a parsed <see cref="ListProvidersFilter"/> against the database and returns one page.
/// Shared by the JSON endpoint and any page in this slice that lists providers.
/// </summary>
public static class ListProvidersHandler
{
    public static async Task<ProviderListResponse> HandleAsync(
        AppDbContext db, ListProvidersFilter filter, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(filter);

        var filtered = ListProvidersQuery.Apply(db.Providers.AsNoTracking(), filter);
        var total = await filtered.CountAsync(cancellationToken);

        var ordered = ListProvidersSort.Apply(filtered, filter.Sort, db.SourceItems)
            ?? throw new InvalidOperationException($"Sort '{filter.Sort}' passed validation but is unknown.");
        var skip = (int)Math.Min((long)(filter.Page - 1) * filter.PageSize, int.MaxValue);

        var rows = await ordered
            .Skip(skip)
            .Take(filter.PageSize)
            .Select(p => new Row(
                p.Id, p.Slug, p.Name, p.Website, p.BasePriceUsd, p.CountriesCovered, p.FoundedYear, p.HeadquartersCountry,
                p.Headquarters == null ? null : p.Headquarters.Name, p.EntityModel,
                p.Services.OrderBy(ps => ps.Service!.SortOrder).Select(ps => ps.Service!.Slug).ToList(), p.OwnedEntities, db.SourceItems.Count(s => s.ProviderId == p.Id), p.UpdatedAt))
            .ToListAsync(cancellationToken);

        var items = rows.ConvertAll(r => new ProviderSummary(
            r.Id, r.Slug, r.Name, r.Website, r.BasePriceUsd, r.CountriesCovered, r.FoundedYear, r.HeadquartersCountry,
            r.HeadquartersCountryName, r.EntityModel.ToString(), r.Services, r.OwnedEntities, r.SourceCount, r.UpdatedAt));

        return new ProviderListResponse(items, filter.Page, filter.PageSize, total);
    }

    /// <summary>Countries at least one provider lists, for the country filter; ordered by name (culture-aware, in memory).</summary>
    public static async Task<IReadOnlyList<CountryOption>> LoadCountryOptionsAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        var options = await db.Countries.AsNoTracking()
            // Through Providers, so the visibility filter applies (a hidden provider's countries are not options).
            .Where(c => db.Providers.Any(p => p.Countries.Any(pc => pc.CountryCode == c.Code)))
            .Select(c => new CountryOption(c.Code, c.Name))
            .ToListAsync(cancellationToken);
        return options.OrderBy(o => o.Name, StringComparer.InvariantCulture).ToList();
    }

    /// <summary>
    /// Services at least one provider offers, plus the <paramref name="include"/> slugs (e.g. the current filter, so it stays
    /// checked even when nothing matches); in display order.
    /// </summary>
    public static async Task<IReadOnlyList<ServiceOption>> LoadServiceOptionsAsync(
        AppDbContext db, IReadOnlyCollection<string> include, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(include);
        return await db.Services.AsNoTracking()
            .Where(s => db.Providers.Any(p => p.Services.Any(ps => ps.ServiceId == s.Id)) || include.Contains(s.Slug)) // visible providers only
            .OrderBy(s => s.SortOrder)
            .Select(s => new ServiceOption(s.Slug, s.Name))
            .ToListAsync(cancellationToken);
    }

    private sealed record Row(
        int Id,
        string? Slug,
        string Name,
        string? Website,
        int? BasePriceUsd,
        int? CountriesCovered,
        int? FoundedYear,
        string? HeadquartersCountry,
        string? HeadquartersCountryName,
        EntityModel EntityModel,
        List<string> Services,
        int? OwnedEntities,
        int SourceCount,
        DateTimeOffset UpdatedAt);
}
