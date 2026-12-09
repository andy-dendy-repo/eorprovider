using EorProvider.Api.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.Api.Features.Admin.ListProviders;

/// <summary>
/// The admin provider list, shared by the admin home page and <c>GET /api/admin/providers</c>: every provider (hidden ones
/// included) sorted by name, <see cref="PageSize"/> per page, optionally searched by name or slug (case-insensitive).
/// </summary>
public static class AdminProviderListQuery
{
    public const int PageSize = 50;

    /// <summary>One page of the list; <paramref name="page"/> is clamped to the existing pages.</summary>
    public static async Task<AdminProviderListResponse> HandleAsync(
        AppDbContext db, string? search, int page, CancellationToken cancellationToken)
    {
        var query = AdminProviders.All(db).AsNoTracking();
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
            .OrderBy(p => p.Name)
            .ThenBy(p => p.Id)
            .Skip((page - 1) * PageSize)
            .Take(PageSize)
            .Select(p => new ProviderRow(
                p.Id, p.Name, p.Slug, p.Website, p.BasePriceUsd, p.CountriesCovered, p.UpdatedAt, p.IsVisible))
            .ToListAsync(cancellationToken);
        return new AdminProviderListResponse(items, page, PageSize, total);
    }
}

/// <summary>One page of the admin provider list.</summary>
public sealed record AdminProviderListResponse(IReadOnlyList<ProviderRow> Items, int Page, int PageSize, int Total);

/// <summary>One provider in the admin list. <see cref="IsVisible"/> false: hidden from the public site.</summary>
public sealed record ProviderRow(
    int Id, string Name, string? Slug, string? Website, int? BasePriceUsd, int? CountriesCovered, DateTimeOffset UpdatedAt, bool IsVisible);
