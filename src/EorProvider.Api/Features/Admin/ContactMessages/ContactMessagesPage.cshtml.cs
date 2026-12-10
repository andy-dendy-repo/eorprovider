using System.Globalization;
using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.Api.Features.Admin.ContactMessages;

/// <summary>
/// <c>/{Admin:Path}/messages</c>: contact form messages, newest first, <see cref="PageSize"/> per page (<c>?p=</c>). The
/// provider is shown even when hidden (query filters ignored). POST <c>?handler=Delete&amp;id=</c> deletes one message and
/// returns to the same page with <c>?deleted=1</c>. Page only, no admin API.
/// </summary>
public sealed class ContactMessagesPageModel(AppDbContext db, AdminSettings admin) : PageModel
{
    public const int PageSize = 50;

    /// <summary>1-based page (<c>?p=</c>; <c>page</c> is a Razor Pages route value).</summary>
    [BindProperty(SupportsGet = true, Name = "p")]
    public int PageNumber { get; set; } = 1;

    /// <summary>Set after a delete, echoed as a notice.</summary>
    [BindProperty(SupportsGet = true, Name = "deleted")]
    public bool Deleted { get; set; }

    public IReadOnlyList<ContactMessageRow> Items { get; private set; } = [];

    public int Total { get; private set; }

    public int TotalPages => Math.Max(1, (int)Math.Ceiling(Total / (double)PageSize));

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        var query = db.ContactMessages.IgnoreQueryFilters().AsNoTracking();
        Total = await query.CountAsync(cancellationToken);
        PageNumber = Math.Clamp(PageNumber, 1, TotalPages);
        Items = await query
            .OrderByDescending(m => m.CreatedAt)
            .ThenByDescending(m => m.Id)
            .Skip((PageNumber - 1) * PageSize)
            .Take(PageSize)
            .Select(m => new ContactMessageRow(
                m.Id,
                m.CreatedAt,
                m.Topic,
                m.Name,
                m.Email,
                m.Company,
                m.ProviderId,
                m.Provider != null ? m.Provider.Name : null,
                m.Message))
            .ToListAsync(cancellationToken);
        ViewData["Title"] = "Messages";
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id, CancellationToken cancellationToken)
    {
        var deleted = await db.ContactMessages.Where(m => m.Id == id).ExecuteDeleteAsync(cancellationToken);
        if (deleted == 0)
        {
            return NotFound();
        }

        return LocalRedirect(PageUrl(PageNumber, deleted: true));
    }

    /// <summary>This list at another page.</summary>
    public string PageUrl(int page, bool deleted = false)
    {
        var pairs = new List<KeyValuePair<string, string?>>();
        if (page > 1)
        {
            pairs.Add(new("p", page.ToString(CultureInfo.InvariantCulture)));
        }

        if (deleted)
        {
            pairs.Add(new("deleted", "true"));
        }

        return admin.Url("messages") + QueryString.Create(pairs).ToUriComponent();
    }

    /// <summary>Label of a stored topic.</summary>
    public static string TopicLabel(ContactTopic topic) => topic switch
    {
        ContactTopic.ListingInquiry => "Listing inquiry",
        ContactTopic.DataCorrection => "Data correction",
        _ => "Other",
    };
}

/// <summary>One message in the admin list.</summary>
/// <param name="CreatedAt">UTC.</param>
/// <param name="ProviderName">Null when the message is not about a provider or the provider was deleted.</param>
public sealed record ContactMessageRow(
    int Id, DateTime CreatedAt, ContactTopic Topic, string Name, string Email, string? Company, int? ProviderId, string? ProviderName, string Message);
