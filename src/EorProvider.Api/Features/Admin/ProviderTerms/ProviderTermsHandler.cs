using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.Api.Features.Admin.ProviderTerms;

/// <summary>
/// A provider's fees and contract terms (one row per kind), shared by the admin terms page and
/// <c>/api/admin/providers/{id}/terms/{kind}</c>. A row written here is manual (<c>SourceItemId</c> null): imports never
/// overwrite it. Writes set the provider's <c>UpdatedAt</c> and evict the public pages.
/// </summary>
public static class ProviderTermsHandler
{
    public static async Task<IReadOnlyList<ProviderTermRow>> ListAsync(AppDbContext db, int providerId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        var rows = await db.ProviderTerms.AsNoTracking()
            .Where(f => f.ProviderId == providerId)
            .Select(f => new { f.Id, f.Kind, f.Status, f.Text, f.SourceUrl, f.VerifiedOn, Manual = f.SourceItemId == null })
            .ToListAsync(cancellationToken);
        return rows
            .OrderBy(f => f.Kind)
            .Select(f => new ProviderTermRow(f.Id, ApiEnums.Name(f.Kind), ApiEnums.Name(f.Status), f.Text, f.SourceUrl, f.VerifiedOn, f.Manual))
            .ToList();
    }

    /// <summary>Creates or replaces the provider's term of <paramref name="kind"/> (kebab-case <see cref="TermKind"/>).</summary>
    public static async Task<WriteResult<ProviderTermRow>> UpsertAsync(
        AppDbContext db,
        IOutputCacheStore outputCache,
        int providerId,
        string? kind,
        ProviderTermRequest request,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(request);
        if (!await AdminProviders.ExistsAsync(db, providerId, cancellationToken))
        {
            return WriteResult.NotFound<ProviderTermRow>();
        }

        var errors = new FieldErrors();
        var termKind = errors.Enum(kind, "kind", default(TermKind), required: true);
        var status = errors.Enum(request.Status, "status", default(TermStatus), required: true);
        var text = errors.Text(request.Text, "text", FieldLengths.TermText);
        var sourceUrl = errors.HttpUrl(request.SourceUrl, "sourceUrl", FieldLengths.Url);
        if (errors.Any)
        {
            return WriteResult.Invalid<ProviderTermRow>(errors);
        }

        var row = await db.ProviderTerms.FirstOrDefaultAsync(f => f.ProviderId == providerId && f.Kind == termKind, cancellationToken);
        var created = row is null;
        if (row is null)
        {
            row = new ProviderTerm { ProviderId = providerId, Kind = termKind };
            db.ProviderTerms.Add(row);
        }

        row.Status = status;
        row.Text = text;
        row.SourceUrl = sourceUrl;
        row.VerifiedOn = request.VerifiedOn;
        row.SourceItemId = null; // manual from now on: imports leave it alone
        await db.SaveChangesAsync(cancellationToken);
        await AdminProviders.ChangedAsync(db, outputCache, providerId, now, cancellationToken);

        return WriteResult.Saved(
            new ProviderTermRow(row.Id, ApiEnums.Name(row.Kind), ApiEnums.Name(row.Status), row.Text, row.SourceUrl, row.VerifiedOn, true),
            created);
    }

    /// <summary>Removes the provider's term of <paramref name="kind"/>; false when the provider, the kind or the row does not exist.</summary>
    public static async Task<bool> DeleteAsync(
        AppDbContext db, IOutputCacheStore outputCache, int providerId, string? kind, DateTimeOffset now, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        if (!ApiEnums.TryParse<TermKind>(kind, out var termKind) || !await AdminProviders.ExistsAsync(db, providerId, cancellationToken))
        {
            return false;
        }

        var deleted = await db.ProviderTerms
            .Where(f => f.ProviderId == providerId && f.Kind == termKind)
            .ExecuteDeleteAsync(cancellationToken);
        if (deleted == 0)
        {
            return false;
        }

        await AdminProviders.ChangedAsync(db, outputCache, providerId, now, cancellationToken);
        return true;
    }
}

/// <summary>Body of <c>PUT /api/admin/providers/{id}/terms/{kind}</c> (and the admin terms form). Enum values are kebab-case.</summary>
public sealed class ProviderTermRequest
{
    [System.ComponentModel.Description("Required: not-published, charged, none, offered or not-offered.")]
    public string? Status { get; set; }

    [System.ComponentModel.Description("E.g. \"1 month's gross salary plus 20%\".")]
    public string? Text { get; set; }

    [System.ComponentModel.Description("The vendor page that states the fact.")]
    public string? SourceUrl { get; set; }

    public DateOnly? VerifiedOn { get; set; }
}

/// <summary>A term. <c>manual</c>: entered by hand, never overwritten by imports.</summary>
public sealed record ProviderTermRow(int Id, string Kind, string Status, string? Text, string? SourceUrl, DateOnly? VerifiedOn, bool Manual);
