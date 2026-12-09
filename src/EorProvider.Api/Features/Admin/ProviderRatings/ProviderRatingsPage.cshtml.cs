using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.Api.Features.Admin.ProviderRatings;

/// <summary>
/// <c>/{Admin:Path}/providers/{id}/ratings</c>: the provider's ratings with Edit (<c>?edit={platform}</c> prefills the form) and
/// Delete, and a form that adds or replaces one rating. Writes go through <see cref="ProviderRatingsHandler"/> (shared with the admin API);
/// invalid input answers 400 with the errors.
/// </summary>
public sealed class ProviderRatingsPageModel(AppDbContext db, IOutputCacheStore outputCache, TimeProvider clock, AdminSettings admin)
    : PageModel
{
    public static IReadOnlyList<string> PlatformOptions { get; } = ApiEnums.Names<RatingPlatform>();

    [BindProperty]
    public ProviderRatingRequest Form { get; set; } = new();

    /// <summary>Platform of the form (kebab-case).</summary>
    [BindProperty]
    public string? Platform { get; set; }

    /// <summary>Platform whose row prefills the form.</summary>
    [BindProperty(SupportsGet = true, Name = "edit")]
    public string? Edit { get; set; }

    /// <summary>Notice of the previous write.</summary>
    [BindProperty(SupportsGet = true, Name = "done")]
    public string? Done { get; set; }

    public int ProviderId { get; private set; }

    public string ProviderName { get; private set; } = string.Empty;

    public IReadOnlyList<ProviderRatingRow> Rows { get; private set; } = [];

    public IReadOnlyList<string> Errors { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(int id, CancellationToken cancellationToken)
    {
        if (!await LoadAsync(id, cancellationToken))
        {
            return NotFound();
        }

        if (Rows.FirstOrDefault(r => string.Equals(r.Platform, Edit, StringComparison.OrdinalIgnoreCase)) is { } row)
        {
            Platform = row.Platform;
            Form = new ProviderRatingRequest
            {
                Score = row.Score,
                Scale = row.Scale,
                ReviewCount = row.ReviewCount,
                SourceUrl = row.SourceUrl,
                VerifiedOn = row.VerifiedOn,
            };
        }

        return Page();
    }

    public async Task<IActionResult> OnPostAsync(int id, CancellationToken cancellationToken)
    {
        if (ModelState.IsValid)
        {
            var result = await ProviderRatingsHandler.UpsertAsync(db, outputCache, id, Platform, Form, clock.GetUtcNow(), cancellationToken);
            if (result.Status == WriteStatus.NotFound)
            {
                return NotFound();
            }

            if (result.Succeeded)
            {
                return LocalRedirect(PageUrl(id, "Saved " + result.Value!.Platform));
            }

            Errors = result.Errors.SelectMany(e => e.Value.Select(m => $"{e.Key}: {m}")).ToList();
        }
        else
        {
            Errors = ModelState.Where(e => e.Value is not null).SelectMany(e => e.Value!.Errors.Select(m => $"{e.Key}: {m.ErrorMessage}")).ToList();
        }

        if (!await LoadAsync(id, cancellationToken))
        {
            return NotFound();
        }

        Response.StatusCode = StatusCodes.Status400BadRequest;
        return Page();
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id, string? platform, CancellationToken cancellationToken) =>
        await ProviderRatingsHandler.DeleteAsync(db, outputCache, id, platform, clock.GetUtcNow(), cancellationToken)
            ? LocalRedirect(PageUrl(id, "Deleted " + platform))
            : NotFound();

    private string PageUrl(int id, string done) => admin.Url($"providers/{id}/ratings") + "?done=" + Uri.EscapeDataString(done);

    private async Task<bool> LoadAsync(int id, CancellationToken cancellationToken)
    {
        var name = await AdminProviders.All(db).AsNoTracking().Where(p => p.Id == id).Select(p => p.Name).FirstOrDefaultAsync(cancellationToken);
        if (name is null)
        {
            return false;
        }

        ProviderId = id;
        ProviderName = name;
        Rows = await ProviderRatingsHandler.ListAsync(db, id, cancellationToken);
        ViewData["Title"] = $"{name}: ratings";
        return true;
    }
}
