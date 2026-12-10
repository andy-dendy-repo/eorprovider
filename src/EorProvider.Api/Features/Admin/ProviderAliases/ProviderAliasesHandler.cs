using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.Api.Features.Admin.ProviderAliases;

/// <summary>
/// Lists, adds and deletes the aliases imports match a provider by. Aliases are normalized like the import
/// (<see cref="AliasNormalizer.Normalize"/>) and unique across all providers. Shared by the admin API and the Aliases tab.
/// </summary>
public static class ProviderAliasesHandler
{
    public static async Task<AdminResult<IReadOnlyList<AliasRow>>> ListAsync(AppDbContext db, int id, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        if (!await db.Providers.IgnoreQueryFilters().AnyAsync(p => p.Id == id, cancellationToken))
        {
            return AdminResult.NotFound<IReadOnlyList<AliasRow>>();
        }

        IReadOnlyList<AliasRow> rows = await db.ProviderAliases.IgnoreQueryFilters().AsNoTracking()
            .Where(a => a.ProviderId == id)
            .OrderBy(a => a.Alias)
            .Select(a => new AliasRow(a.Id, a.Alias))
            .ToListAsync(cancellationToken);
        return AdminResult.Ok(rows);
    }

    public static async Task<AdminResult<AliasRow>> AddAsync(
        AppDbContext db, IOutputCacheStore outputCache, TimeProvider clock, int id, AliasInput? input, CancellationToken cancellationToken)
    {
        var provider = await AdminWrites.FindProviderAsync(db, id, cancellationToken);
        if (provider is null)
        {
            return AdminResult.NotFound<AliasRow>();
        }

        var errors = new AdminErrors();
        var text = errors.Text(input?.Alias, "alias", FieldLengths.Name, required: true);
        if (errors.Any)
        {
            return AdminResult.Invalid<AliasRow>(errors.Result);
        }

        var alias = AliasNormalizer.Normalize(text!);
        var owner = await db.ProviderAliases.IgnoreQueryFilters().AsNoTracking()
            .Where(a => a.Alias == alias)
            .Select(a => (int?)a.ProviderId)
            .FirstOrDefaultAsync(cancellationToken);
        if (owner is not null)
        {
            return AdminResult.Invalid<AliasRow>("alias", owner == id
                ? "This provider already has this alias."
                : "Another provider already has this alias.");
        }

        var row = new ProviderAlias { ProviderId = id, Alias = alias };
        db.ProviderAliases.Add(row);
        await AdminWrites.SaveAsync(db, provider, outputCache, clock, cancellationToken);
        return AdminResult.Ok(new AliasRow(row.Id, row.Alias));
    }

    public static async Task<AdminResult<int>> DeleteAsync(
        AppDbContext db, IOutputCacheStore outputCache, TimeProvider clock, int id, int aliasId, CancellationToken cancellationToken)
    {
        var provider = await AdminWrites.FindProviderAsync(db, id, cancellationToken);
        var alias = provider is null
            ? null
            : await db.ProviderAliases.IgnoreQueryFilters().FirstOrDefaultAsync(a => a.Id == aliasId && a.ProviderId == id, cancellationToken);
        if (provider is null || alias is null)
        {
            return AdminResult.NotFound<int>();
        }

        db.ProviderAliases.Remove(alias);
        await AdminWrites.SaveAsync(db, provider, outputCache, clock, cancellationToken);
        return AdminResult.Ok(aliasId);
    }
}
