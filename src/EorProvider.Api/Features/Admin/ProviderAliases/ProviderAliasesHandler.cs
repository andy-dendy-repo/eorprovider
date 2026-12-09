using System.Text.RegularExpressions;
using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.Api.Features.Admin.ProviderAliases;

/// <summary>
/// A provider's aliases (other spellings of its name that imports match on), shared by the admin aliases page and
/// <c>/api/admin/providers/{id}/aliases</c>. Aliases are normalized like the import does (lower-case, trimmed, whitespace
/// collapsed) and unique across all providers. Writes set the provider's <c>UpdatedAt</c> and evict the public pages.
/// </summary>
public static partial class ProviderAliasesHandler
{
    public static async Task<IReadOnlyList<ProviderAliasRow>> ListAsync(AppDbContext db, int providerId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        return await db.ProviderAliases.AsNoTracking()
            .Where(a => a.ProviderId == providerId)
            .OrderBy(a => a.Alias)
            .Select(a => new ProviderAliasRow(a.Id, a.Alias))
            .ToListAsync(cancellationToken);
    }

    /// <summary>Adds an alias. Conflict when any provider (this one included) already has it.</summary>
    public static async Task<WriteResult<ProviderAliasRow>> AddAsync(
        AppDbContext db,
        IOutputCacheStore outputCache,
        int providerId,
        ProviderAliasRequest request,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(request);
        if (!await AdminProviders.ExistsAsync(db, providerId, cancellationToken))
        {
            return WriteResult.NotFound<ProviderAliasRow>();
        }

        var errors = new FieldErrors();
        var alias = errors.Text(request.Alias is null ? null : Normalize(request.Alias), "alias", FieldLengths.Name, required: true);
        if (errors.Any)
        {
            return WriteResult.Invalid<ProviderAliasRow>(errors);
        }

        var owner = await db.ProviderAliases.AsNoTracking()
            .Where(a => a.Alias == alias)
            .Select(a => (int?)a.ProviderId)
            .FirstOrDefaultAsync(cancellationToken);
        if (owner is { } ownerId)
        {
            return WriteResult.Conflict<ProviderAliasRow>(
                "alias", ownerId == providerId ? "This provider already has this alias." : $"Provider {ownerId} already has this alias.");
        }

        var row = new ProviderAlias { ProviderId = providerId, Alias = alias! };
        db.ProviderAliases.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        await AdminProviders.ChangedAsync(db, outputCache, providerId, now, cancellationToken);
        return WriteResult.Saved(new ProviderAliasRow(row.Id, row.Alias), created: true);
    }

    /// <summary>Removes alias <paramref name="aliasId"/>; false when it does not exist or belongs to another provider.</summary>
    public static async Task<bool> DeleteAsync(
        AppDbContext db, IOutputCacheStore outputCache, int providerId, int aliasId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        var deleted = await db.ProviderAliases
            .Where(a => a.Id == aliasId && a.ProviderId == providerId)
            .ExecuteDeleteAsync(cancellationToken);
        if (deleted == 0)
        {
            return false;
        }

        await AdminProviders.ChangedAsync(db, outputCache, providerId, now, cancellationToken);
        return true;
    }

    /// <summary>Same as the import's alias normalization: lower-case, trimmed, inner whitespace collapsed to one space.</summary>
    public static string Normalize(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return Whitespace().Replace(value.Trim(), " ").ToLowerInvariant();
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}

/// <summary>Body of <c>POST /api/admin/providers/{id}/aliases</c> (and the admin aliases form).</summary>
public sealed class ProviderAliasRequest
{
    [System.ComponentModel.Description("Another spelling of the name; stored lower-case with whitespace collapsed.")]
    public string? Alias { get; set; }
}

/// <summary>An alias (normalized).</summary>
public sealed record ProviderAliasRow(int Id, string Alias);
