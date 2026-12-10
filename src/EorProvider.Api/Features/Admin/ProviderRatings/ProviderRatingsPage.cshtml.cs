using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.OutputCaching;

namespace EorProvider.Api.Features.Admin.ProviderRatings;

/// <summary>
/// Ratings tab <c>/{Admin:Path}/providers/{id}/ratings</c>: the rating rows, an add-or-save form (<c>?handler=upsert</c>,
/// prefilled by <c>?edit={platform}</c>) and a delete button per row (<c>?handler=delete&amp;platform=</c>), all through
/// <see cref="ProviderRatingsHandler"/>. Writes redirect back with a notice; invalid input answers 400 with the form.
/// </summary>
public sealed class ProviderRatingsPageModel(AppDbContext db, IOutputCacheStore outputCache, TimeProvider clock, AdminSettings admin)
    : PageModel
{
    public static IReadOnlyList<string> PlatformOptions { get; } = Enum.GetNames<RatingPlatform>();

    [BindProperty]
    public RatingInput Input { get; set; } = new();

    /// <summary>The platform of the form (posted as <c>platform</c>).</summary>
    [BindProperty(Name = "platform")]
    public string? Platform { get; set; }

    public ProviderAdminHeader Header { get; private set; } = null!;

    public IReadOnlyList<RatingRow> Rows { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(int id, string? edit, CancellationToken cancellationToken)
    {
        if (!await LoadAsync(id, cancellationToken))
        {
            return NotFound();
        }

        if (Rows.FirstOrDefault(r => string.Equals(r.Platform, edit, StringComparison.OrdinalIgnoreCase)) is { } row)
        {
            Platform = row.Platform;
            Input = new RatingInput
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

    public async Task<IActionResult> OnPostUpsertAsync(int id, CancellationToken cancellationToken)
    {
        var result = ModelState.IsValid
            ? await ProviderRatingsHandler.UpsertAsync(db, outputCache, clock, id, Platform, Input, cancellationToken)
            : null;
        if (result?.Outcome == AdminOutcome.NotFound)
        {
            return NotFound();
        }

        if (result is null || result.Outcome == AdminOutcome.Invalid)
        {
            result?.CopyErrorsTo(ModelState);
            if (!await LoadAsync(id, cancellationToken))
            {
                return NotFound();
            }

            Response.StatusCode = StatusCodes.Status400BadRequest;
            return Page();
        }

        return TabRedirect(id, "saved");
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id, CancellationToken cancellationToken)
    {
        var result = await ProviderRatingsHandler.DeleteAsync(db, outputCache, clock, id, Platform, cancellationToken);
        return result.IsOk ? TabRedirect(id, "deleted") : NotFound();
    }

    private LocalRedirectResult TabRedirect(int id, string notice) =>
        LocalRedirect(admin.Url(ProviderAdminTabs.Url(id, ProviderAdminTabs.Ratings)) + "?notice=" + notice);

    private async Task<bool> LoadAsync(int id, CancellationToken cancellationToken)
    {
        var header = await AdminWrites.HeaderAsync(db, id, ProviderAdminTabs.Ratings, cancellationToken);
        var rows = await ProviderRatingsHandler.ListAsync(db, id, cancellationToken);
        if (header is null || !rows.IsOk)
        {
            return false;
        }

        Header = header;
        Rows = rows.Value!;
        ViewData["Title"] = $"Ratings of {header.Name}";
        return true;
    }
}
