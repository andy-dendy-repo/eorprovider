using System.Globalization;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace EorProvider.Api.Features.Admin.ListProviders;

/// <summary>
/// Admin home <c>/{Admin:Path}/</c>: every provider sorted by name, <see cref="PageSize"/> per page, searchable by name or
/// slug (<c>?q=</c>, case-insensitive), hidden providers included (badge and Hide/Show button), with links to edit, delete and
/// create. Shares <see cref="AdminProviderListQuery"/> with <c>GET /api/admin/providers</c>. <c>?saved=</c> / <c>?deleted=</c> show the
/// result of the previous write.
/// </summary>
public sealed class ListProvidersPageModel(AppDbContext db, AdminSettings admin) : PageModel
{
    public const int PageSize = AdminProviderListQuery.PageSize;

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
        var list = await AdminProviderListQuery.HandleAsync(db, Search, PageNumber, cancellationToken);
        Items = list.Items;
        Total = list.Total;
        PageNumber = list.Page;
        ViewData["Title"] = "Providers";
    }

    /// <summary>This page's URL (path and query), the return URL of the Hide/Show buttons.</summary>
    public string CurrentUrl => PageUrl(PageNumber);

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
