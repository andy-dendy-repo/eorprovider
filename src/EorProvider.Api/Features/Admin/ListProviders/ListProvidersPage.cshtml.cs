using System.Globalization;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.Api.Features.Admin.ListProviders;

/// <summary>
/// Admin home <c>/{Admin:Path}/</c>: every provider sorted by name, <see cref="PageSize"/> per page, searchable by name or
/// slug (<c>?q=</c>, case-insensitive), with links to edit, delete and create. <c>?saved=</c> / <c>?deleted=</c> show the
/// result of the previous write.
/// </summary>
public sealed class ListProvidersPageModel(AppDbContext db, AdminSettings admin) : PageModel
{
    public const int PageSize = 50;

    [BindProperty(SupportsGet = true, Name = "q")]
    public string? Search { get; set; }

    /// <summary>1-based page (<c>?p=</c>; <c>page</c> is a Razor Pages route value).</summary>
    [BindProperty(SupportsGet = true, Name = "p")]
    public int PageNumber { get; set; } = 1;

    /// <summary>Slug of the provider just saved, echoed as a notice.</summary>
    [BindProperty(SupportsGet = true, Name = "saved")]
    public string? Saved { get; set; }

    /// <summary>Name of the provider just deleted, echoed as a notice.</summary>
    [BindProperty(SupportsGet = true, Name = "deleted")]
    public string? Deleted { get; set; }

    public IReadOnlyList<ProviderRow> Items { get; private set; } = [];

    public int Total { get; private set; }

    public int TotalPages => Math.Max(1, (int)Math.Ceiling(Total / (double)PageSize));

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        var query = db.Providers.AsNoTracking();
        var term = Search?.Trim();
        if (!string.IsNullOrEmpty(term))
        {
            term = term[..Math.Min(term.Length, FieldLengths.Name)].ToLowerInvariant();
#pragma warning disable CA1304, CA1311, CA1862 // ToLower() is translated to SQLite lower(); culture does not apply.
            query = query.Where(p => p.Name.ToLower().Contains(term) || (p.Slug != null && p.Slug.Contains(term)));
#pragma warning restore CA1304, CA1311, CA1862
        }

        Total = await query.CountAsync(cancellationToken);
        PageNumber = Math.Clamp(PageNumber, 1, TotalPages);
        Items = await query
            .OrderBy(p => p.Name)
            .ThenBy(p => p.Id)
            .Skip((PageNumber - 1) * PageSize)
            .Take(PageSize)
            .Select(p => new ProviderRow(p.Id, p.Name, p.Slug, p.Website, p.BasePriceUsd, p.CountriesCovered, p.UpdatedAt))
            .ToListAsync(cancellationToken);
        ViewData["Title"] = "Providers";
    }

    /// <summary>This list at another page, keeping the search.</summary>
    public string PageUrl(int page)
    {
        var pairs = new List<KeyValuePair<string, string?>>();
        if (!string.IsNullOrWhiteSpace(Search))
        {
            pairs.Add(new("q", Search.Trim()));
        }

        if (page > 1)
        {
            pairs.Add(new("p", page.ToString(CultureInfo.InvariantCulture)));
        }

        return admin.Url() + QueryString.Create(pairs).ToUriComponent();
    }
}

/// <summary>One provider in the admin list.</summary>
public sealed record ProviderRow(
    int Id, string Name, string? Slug, string? Website, int? BasePriceUsd, int? CountriesCovered, DateTimeOffset UpdatedAt);
