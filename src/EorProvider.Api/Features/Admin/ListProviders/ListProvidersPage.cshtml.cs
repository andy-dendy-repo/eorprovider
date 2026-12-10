using System.Globalization;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace EorProvider.Api.Features.Admin.ListProviders;

/// <summary>
/// Admin home <c>/{Admin:Path}/</c>: every provider (hidden ones badged) in the public list order (sort order, then name), <see cref="PageSize"/> per page,
/// searchable by name or slug (<c>?q=</c>, case-insensitive), with Show/Hide buttons and links to edit, delete and create;
/// same query as <c>GET /api/admin/providers</c> (<see cref="AdminListProvidersHandler"/>). <c>?saved=</c> / <c>?deleted=</c> /
/// <c>?notice=</c> show the result of the previous write.
/// </summary>
public sealed class ListProvidersPageModel(AppDbContext db, AdminSettings admin) : PageModel
{
    public const int PageSize = AdminListProvidersHandler.PageSize;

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
        var list = await AdminListProvidersHandler.ListAsync(db, Search, PageNumber, cancellationToken);
        Total = list.Total;
        PageNumber = list.Page;
        Items = list.Items;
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
