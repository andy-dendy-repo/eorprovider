using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.OutputCaching;

namespace EorProvider.Api.Features.Admin.ProviderPrices;

/// <summary>
/// Prices tab <c>/{Admin:Path}/providers/{id}/prices</c>: the price rows, an add form (<c>?handler=add</c>), an edit form for
/// <c>?edit={priceId}</c> (<c>?handler=update&amp;priceId=</c>) and a delete button per row (<c>?handler=delete&amp;priceId=</c>),
/// all through <see cref="ProviderPricesHandler"/>. Writes redirect back with a notice; invalid input answers 400 with the form.
/// </summary>
public sealed class ProviderPricesPageModel(AppDbContext db, IOutputCacheStore outputCache, TimeProvider clock, AdminSettings admin)
    : PageModel
{
    public static IReadOnlyList<string> ServiceOptions { get; } = Enum.GetNames<ServiceKind>();
    public static IReadOnlyList<string> StatusOptions { get; } = Enum.GetNames<PriceStatus>();
    public static IReadOnlyList<string> PeriodOptions { get; } = Enum.GetNames<PricePeriod>();
    public static IReadOnlyList<string> BillingOptions { get; } = Enum.GetNames<BillingCycle>();

    [BindProperty]
    public PriceInput Input { get; set; } = new();

    public ProviderAdminHeader Header { get; private set; } = null!;

    public IReadOnlyList<PriceRow> Rows { get; private set; } = [];

    /// <summary>The row the form edits; null = the form adds a price.</summary>
    public int? EditingId { get; private set; }

    public async Task<IActionResult> OnGetAsync(int id, int? edit, CancellationToken cancellationToken)
    {
        if (!await LoadAsync(id, cancellationToken))
        {
            return NotFound();
        }

        if (edit is { } priceId && Rows.FirstOrDefault(r => r.Id == priceId) is { } row)
        {
            EditingId = priceId;
            Input = new PriceInput
            {
                Service = row.Service,
                Plan = row.Plan,
                CountryCode = row.CountryCode,
                Status = row.Status,
                AmountMinor = row.AmountMinor,
                Currency = row.Currency,
                AmountUsdMinor = row.AmountUsdMinor,
                Period = row.Period,
                Billing = row.Billing,
                IsStartingPrice = row.IsStartingPrice,
                AsStated = row.AsStated,
                SourceUrl = row.SourceUrl,
                VerifiedOn = row.VerifiedOn,
            };
        }

        return Page();
    }

    public Task<IActionResult> OnPostAddAsync(int id, CancellationToken cancellationToken) =>
        WriteAsync(id, null, "added", () => ProviderPricesHandler.AddAsync(db, outputCache, clock, id, Input, cancellationToken), cancellationToken);

    public Task<IActionResult> OnPostUpdateAsync(int id, int priceId, CancellationToken cancellationToken) =>
        WriteAsync(id, priceId, "saved", () => ProviderPricesHandler.UpdateAsync(db, outputCache, clock, id, priceId, Input, cancellationToken), cancellationToken);

    public async Task<IActionResult> OnPostDeleteAsync(int id, int priceId, CancellationToken cancellationToken)
    {
        var result = await ProviderPricesHandler.DeleteAsync(db, outputCache, clock, id, priceId, cancellationToken);
        return result.IsOk ? TabRedirect(id, "deleted") : NotFound();
    }

    private async Task<IActionResult> WriteAsync<T>(
        int id, int? editingId, string notice, Func<Task<AdminResult<T>>> write, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) // values that did not bind, e.g. letters in a number field
        {
            return await InvalidAsync(id, editingId, cancellationToken);
        }

        var result = await write();
        switch (result.Outcome)
        {
            case AdminOutcome.NotFound:
                return NotFound();
            case AdminOutcome.Invalid:
                result.CopyErrorsTo(ModelState);
                return await InvalidAsync(id, editingId, cancellationToken);
            default:
                return TabRedirect(id, notice);
        }
    }

    private async Task<IActionResult> InvalidAsync(int id, int? editingId, CancellationToken cancellationToken)
    {
        if (!await LoadAsync(id, cancellationToken))
        {
            return NotFound();
        }

        EditingId = editingId;
        Response.StatusCode = StatusCodes.Status400BadRequest;
        return Page();
    }

    private LocalRedirectResult TabRedirect(int id, string notice) =>
        LocalRedirect(admin.Url(ProviderAdminTabs.Url(id, ProviderAdminTabs.Prices)) + "?notice=" + notice);

    private async Task<bool> LoadAsync(int id, CancellationToken cancellationToken)
    {
        var header = await AdminWrites.HeaderAsync(db, id, ProviderAdminTabs.Prices, cancellationToken);
        var rows = await ProviderPricesHandler.ListAsync(db, id, cancellationToken);
        if (header is null || !rows.IsOk)
        {
            return false;
        }

        Header = header;
        Rows = rows.Value!;
        ViewData["Title"] = $"Prices of {header.Name}";
        return true;
    }
}
