using EorProvider.Api.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.Api.Features.Admin.ListProviders;

/// <summary>
/// Every provider (hidden ones included) in the public list order (<see cref="Domain.Provider.SortOrder"/>, null last, then name,
/// then id), <see cref="PageSize"/> per page, optionally filtered by name or slug
/// (case-insensitive substring). Shared by the admin home and <c>GET /api/admin/providers</c>.
/// </summary>
public static class AdminListProvidersHandler
{
    public const int PageSize = 50;

    /// <param name="search">Substring of the name or slug; null or blank = all.</param>
    /// <param name="page">1-based; clamped to the available pages.</param>
    public static async Task<AdminProviderList> ListAsync(AppDbContext db, string? search, int page, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        var query = db.Providers.IgnoreQueryFilters().AsNoTracking();
        var term = search?.Trim();
        if (!string.IsNullOrEmpty(term))
        {
            term = term[..Math.Min(term.Length, FieldLengths.Name)].ToLowerInvariant();
#pragma warning disable CA1304, CA1311, CA1862 // ToLower() is translated to SQLite lower(); culture does not apply.
            query = query.Where(p => p.Name.ToLower().Contains(term) || (p.Slug != null && p.Slug.Contains(term)));
#pragma warning restore CA1304, CA1311, CA1862
        }

        var total = await query.CountAsync(cancellationToken);
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
        page = Math.Clamp(page, 1, totalPages);
        var items = await query
            .OrderBy(p => p.SortOrder == null)
            .ThenBy(p => p.SortOrder)
            .ThenBy(p => p.Name)
            .ThenBy(p => p.Id)
            .Skip((page - 1) * PageSize)
            .Take(PageSize)
            .Select(p => new ProviderRow(
                p.Id, p.Name, p.Slug, p.Website, p.BasePriceUsd, p.CountriesCovered, p.SortOrder, p.IsVisible, p.UpdatedAt))
            .ToListAsync(cancellationToken);
        return new AdminProviderList(items, total, page, PageSize, totalPages);
    }
}

/// <summary>One page of the admin provider list.</summary>
/// <param name="Page">The page returned (after clamping).</param>
public sealed record AdminProviderList(IReadOnlyList<ProviderRow> Items, int Total, int Page, int PageSize, int TotalPages);

/// <summary>One provider in the admin list.</summary>
/// <param name="SortOrder">Editor-set position in public lists (lower first, null last).</param>
/// <param name="IsVisible">False: hidden from the public site.</param>
public sealed record ProviderRow(
    int Id,
    string Name,
    string? Slug,
    string? Website,
    int? BasePriceUsd,
    int? CountriesCovered,
    int? SortOrder,
    bool IsVisible,
    DateTimeOffset UpdatedAt);
