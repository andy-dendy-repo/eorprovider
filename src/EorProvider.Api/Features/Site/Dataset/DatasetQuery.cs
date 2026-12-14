using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.Api.Features.Site.Dataset;

/// <summary>Loads every public provider (hidden ones are filtered out by the global query filter) for the dataset page and files.</summary>
public static class DatasetQuery
{
    public static async Task<DatasetSnapshot> LoadAsync(AppDbContext db, SiteSettings site, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(site);

        var rows = await db.Providers.AsNoTracking()
            .InEditorsOrder()
            .Select(p => new
            {
                p.Slug,
                p.Name,
                p.Website,
                p.BasePriceUsd,
                p.CountriesCovered,
                p.OwnedEntities,
                p.EntityModel,
                p.FoundedYear,
                p.HeadquartersCountry,
                HeadquartersCountryName = p.Headquarters == null ? null : p.Headquarters.Name,
                Services = p.Services.OrderBy(ps => ps.Service!.SortOrder).Select(ps => ps.Service!.Slug).ToList(),
                p.UpdatedAt,
            })
            .ToListAsync(cancellationToken);

        var items = rows.ConvertAll(r => new DatasetRow(
            r.Slug,
            r.Name,
            Display.HttpUrl(r.Website),
            r.Slug is null ? null : site.Absolute($"/providers/{r.Slug}"),
            r.BasePriceUsd,
            r.CountriesCovered,
            r.OwnedEntities,
            r.EntityModel.ToString(),
            r.FoundedYear,
            r.HeadquartersCountry,
            r.HeadquartersCountryName,
            r.Services,
            Display.UtcDate(r.UpdatedAt)));

        // DateTimeOffset cannot be aggregated in SQLite: reduce in memory.
        DateOnly? lastUpdated = items.Count == 0 ? null : items.Max(i => i.LastUpdated);
        return new DatasetSnapshot(items, lastUpdated);
    }
}
