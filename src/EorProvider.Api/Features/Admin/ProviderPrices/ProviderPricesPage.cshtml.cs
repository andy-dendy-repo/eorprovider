using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.Api.Features.Admin.ProviderPrices;

/// <summary>
/// <c>/{Admin:Path}/providers/{id}/prices</c>: the provider's prices with Edit (<c>?edit={priceId}</c> prefills the form) and
/// Delete, and a form that adds a price or replaces the edited one. Writes go through <see cref="ProviderPricesHandler"/>
/// (shared with the admin API); invalid input answers 400 with the errors.
/// </summary>
public sealed class ProviderPricesPageModel(AppDbContext db, IOutputCacheStore outputCache, TimeProvider clock, AdminSettings admin)
    : PageModel
{
    public static IReadOnlyList<string> ServiceOptions { get; } = ApiEnums.Names<ServiceKind>();

    public static IReadOnlyList<string> StatusOptions { get; } = ApiEnums.Names<PriceStatus>();

    public static IReadOnlyList<string> PeriodOptions { get; } = ApiEnums.Names<PricePeriod>();

    public static IReadOnlyList<string> BillingOptions { get; } = ApiEnums.Names<BillingCycle>();

    [BindProperty]
    public ProviderPriceRequest Form { get; set; } = new();

    /// <summary>The price being replaced; null adds a new one.</summary>
    [BindProperty]
    public int? PriceId { get; set; }

    /// <summary>Price whose row prefills the form.</summary>
    [BindProperty(SupportsGet = true, Name = "edit")]
    public int? Edit { get; set; }

    /// <summary>Notice of the previous write.</summary>
    [BindProperty(SupportsGet = true, Name = "done")]
    public string? Done { get; set; }

    public int ProviderId { get; private set; }

    public string ProviderName { get; private set; } = string.Empty;

    public IReadOnlyList<ProviderPriceRow> Rows { get; private set; } = [];

    public IReadOnlyList<CountryChoice> Countries { get; private set; } = [];

    public IReadOnlyList<string> Errors { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(int id, CancellationToken cancellationToken)
    {
        if (!await LoadAsync(id, cancellationToken))
        {
            return NotFound();
        }

        if (Rows.FirstOrDefault(r => r.Id == Edit) is { } row)
        {
            PriceId = row.Id;
            Form = new ProviderPriceRequest
            {
                Service = row.Service,
                Plan = row.Plan,
                CountryCode = row.CountryCode,
                Status = row.Status,
                Amount = row.Amount,
                Currency = row.Currency,
                AmountUsd = row.Currency == "USD" ? null : row.AmountUsd,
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

    public async Task<IActionResult> OnPostAsync(int id, CancellationToken cancellationToken)
    {
        if (ModelState.IsValid)
        {
            var result = await ProviderPricesHandler.SaveAsync(db, outputCache, id, PriceId, Form, clock.GetUtcNow(), cancellationToken);
            if (result.Status == WriteStatus.NotFound)
            {
                return NotFound();
            }

            if (result.Succeeded)
            {
                return LocalRedirect(PageUrl(id, $"Saved price {result.Value!.Id}"));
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

    public async Task<IActionResult> OnPostDeleteAsync(int id, int priceId, CancellationToken cancellationToken) =>
        await ProviderPricesHandler.DeleteAsync(db, outputCache, id, priceId, clock.GetUtcNow(), cancellationToken)
            ? LocalRedirect(PageUrl(id, $"Deleted price {priceId}"))
            : NotFound();

    private string PageUrl(int id, string done) => admin.Url($"providers/{id}/prices") + "?done=" + Uri.EscapeDataString(done);

    private async Task<bool> LoadAsync(int id, CancellationToken cancellationToken)
    {
        var name = await AdminProviders.All(db).AsNoTracking().Where(p => p.Id == id).Select(p => p.Name).FirstOrDefaultAsync(cancellationToken);
        if (name is null)
        {
            return false;
        }

        ProviderId = id;
        ProviderName = name;
        Rows = await ProviderPricesHandler.ListAsync(db, id, cancellationToken);
        Countries = (await db.Countries.AsNoTracking().Select(c => new CountryChoice(c.Code, c.Name)).ToListAsync(cancellationToken))
            .OrderBy(c => c.Name, StringComparer.InvariantCulture)
            .ToList();
        ViewData["Title"] = $"{name}: prices";
        return true;
    }
}

/// <summary>One option of the country select.</summary>
public sealed record CountryChoice(string Code, string Name);
