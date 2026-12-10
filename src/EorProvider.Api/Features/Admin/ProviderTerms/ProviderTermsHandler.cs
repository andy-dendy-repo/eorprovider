using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.Api.Features.Admin.ProviderTerms;

/// <summary>
/// Lists, upserts (by kind) and deletes a provider's fees and contract terms. Shared by the admin API and the Terms tab. Kinds
/// and statuses are enum names (case-insensitive). Rows written here are manual (<c>SourceItemId</c> null).
/// </summary>
public static class ProviderTermsHandler
{
    public static async Task<AdminResult<IReadOnlyList<TermRow>>> ListAsync(AppDbContext db, int id, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        if (!await db.Providers.IgnoreQueryFilters().AnyAsync(p => p.Id == id, cancellationToken))
        {
            return AdminResult.NotFound<IReadOnlyList<TermRow>>();
        }

        var terms = await db.ProviderTerms.IgnoreQueryFilters().AsNoTracking()
            .Where(t => t.ProviderId == id)
            .ToListAsync(cancellationToken);
        IReadOnlyList<TermRow> rows = terms.OrderBy(t => t.Kind).Select(ToRow).ToList();
        return AdminResult.Ok(rows);
    }

    public static async Task<AdminResult<TermRow>> UpsertAsync(
        AppDbContext db,
        IOutputCacheStore outputCache,
        TimeProvider clock,
        int id,
        string? kind,
        TermInput? input,
        CancellationToken cancellationToken)
    {
        var provider = await AdminWrites.FindProviderAsync(db, id, cancellationToken);
        if (provider is null)
        {
            return AdminResult.NotFound<TermRow>();
        }

        var errors = new AdminErrors();
        var termKind = errors.EnumValue<TermKind>(kind, "kind");
        if (input is null)
        {
            errors.Add("body", "A JSON body is required.");
            return AdminResult.Invalid<TermRow>(errors.Result);
        }

        var status = errors.EnumValue<TermStatus>(input.Status, "status");
        var text = errors.Text(input.Text, "text", FieldLengths.TermText);
        var sourceUrl = errors.Url(input.SourceUrl, "sourceUrl", FieldLengths.Url);
        if (errors.Any)
        {
            return AdminResult.Invalid<TermRow>(errors.Result);
        }

        var term = await db.ProviderTerms.IgnoreQueryFilters()
            .FirstOrDefaultAsync(t => t.ProviderId == id && t.Kind == termKind, cancellationToken);
        if (term is null)
        {
            term = new ProviderTerm { ProviderId = id, Kind = termKind!.Value };
            db.ProviderTerms.Add(term);
        }

        term.Status = status!.Value;
        term.Text = text;
        term.SourceUrl = sourceUrl;
        term.VerifiedOn = input.VerifiedOn;
        term.SourceItemId = null; // manual from now on: imports never overwrite it
        await AdminWrites.SaveAsync(db, provider, outputCache, clock, cancellationToken);
        return AdminResult.Ok(ToRow(term));
    }

    public static async Task<AdminResult<string>> DeleteAsync(
        AppDbContext db, IOutputCacheStore outputCache, TimeProvider clock, int id, string? kind, CancellationToken cancellationToken)
    {
        var provider = await AdminWrites.FindProviderAsync(db, id, cancellationToken);
        var term = provider is null || !AdminErrors.TryParseEnum<TermKind>(kind, out var termKind)
            ? null
            : await db.ProviderTerms.IgnoreQueryFilters().FirstOrDefaultAsync(t => t.ProviderId == id && t.Kind == termKind, cancellationToken);
        if (provider is null || term is null)
        {
            return AdminResult.NotFound<string>();
        }

        db.ProviderTerms.Remove(term);
        await AdminWrites.SaveAsync(db, provider, outputCache, clock, cancellationToken);
        return AdminResult.Ok(term.Kind.ToString());
    }

    private static TermRow ToRow(ProviderTerm t) =>
        new(t.Kind.ToString(), t.Status.ToString(), t.Text, t.SourceUrl, t.VerifiedOn, t.SourceItemId);
}
