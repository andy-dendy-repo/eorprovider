using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.Api.Features.Admin.ProviderPrices;

/// <summary>
/// A provider's prices, shared by the admin prices page and <c>/api/admin/providers/{id}/prices</c>. Amounts are entered in major
/// units (599.00) and stored in minor units (×100, as everywhere in the app). One price per service, country and plan (the
/// natural key the import merges on). A row written here is manual (<c>SourceItemId</c> null): imports never overwrite it.
/// Writes set the provider's <c>UpdatedAt</c> and evict the public pages; they do not recompute <c>BasePriceUsd</c>.
/// </summary>
public static class ProviderPricesHandler
{
    /// <summary>Largest accepted amount (major units).</summary>
    public const decimal MaxAmount = 1_000_000_000m;

    public static async Task<IReadOnlyList<ProviderPriceRow>> ListAsync(AppDbContext db, int providerId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        var rows = await db.ProviderPrices.AsNoTracking().Where(f => f.ProviderId == providerId).ToListAsync(cancellationToken);
        return rows
            .OrderBy(f => f.Service)
            .ThenBy(f => f.CountryCode, StringComparer.Ordinal)
            .ThenBy(f => f.Plan, StringComparer.Ordinal)
            .ThenBy(f => f.Id)
            .Select(ToRow)
            .ToList();
    }

    /// <summary>Adds a price (<paramref name="priceId"/> null) or replaces price <paramref name="priceId"/> of this provider.</summary>
    public static async Task<WriteResult<ProviderPriceRow>> SaveAsync(
        AppDbContext db,
        IOutputCacheStore outputCache,
        int providerId,
        int? priceId,
        ProviderPriceRequest request,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(request);
        if (!await AdminProviders.ExistsAsync(db, providerId, cancellationToken))
        {
            return WriteResult.NotFound<ProviderPriceRow>();
        }

        ProviderPrice? row = null;
        if (priceId is { } existingId)
        {
            row = await db.ProviderPrices.FirstOrDefaultAsync(f => f.Id == existingId && f.ProviderId == providerId, cancellationToken);
            if (row is null)
            {
                return WriteResult.NotFound<ProviderPriceRow>(); // unknown id or a price of another provider
            }
        }

        var errors = new FieldErrors();
        // "employer-of-record" is the EOR service's public slug; accept it next to the price service name "eor".
        var serviceValue = string.Equals(request.Service?.Trim(), "employer-of-record", StringComparison.OrdinalIgnoreCase)
            ? nameof(ServiceKind.Eor)
            : request.Service;
        var service = errors.Enum(serviceValue, "service", default(ServiceKind), required: true);
        var plan = errors.Text(request.Plan, "plan", FieldLengths.Plan);
        var countryCode = string.IsNullOrWhiteSpace(request.CountryCode) ? null : request.CountryCode.Trim().ToUpperInvariant();
        if (countryCode is not null
            && (countryCode.Length != FieldLengths.CountryCode || !await db.Countries.AnyAsync(c => c.Code == countryCode, cancellationToken)))
        {
            errors.Add("countryCode", "Unknown country. Use an ISO 3166-1 alpha-2 code, e.g. DE, or null for a global price.");
        }

        var status = errors.Enum(request.Status, "status", default(PriceStatus), required: true);
        var amountMinor = Minor(request.Amount, "amount", errors);
        var currency = errors.Text(request.Currency, "currency", FieldLengths.Currency)?.ToUpperInvariant();
        if (currency is not null && (currency.Length != FieldLengths.Currency || !currency.All(char.IsAsciiLetterUpper)))
        {
            errors.Add("currency", "Use an ISO 4217 code, e.g. USD or EUR.");
        }

        if (amountMinor is not null && currency is null)
        {
            errors.Add("currency", "Required with an amount.");
        }

        var amountUsdMinor = currency == "USD" && amountMinor is not null
            ? amountMinor
            : Minor(request.AmountUsd, "amountUsd", errors);
        var period = errors.Enum(request.Period, "period", PricePeriod.PerEmployeeMonth);
        var billing = errors.Enum(request.Billing, "billing", BillingCycle.Unknown);
        var asStated = errors.Text(request.AsStated, "asStated", FieldLengths.AsStated);
        var sourceUrl = errors.HttpUrl(request.SourceUrl, "sourceUrl", FieldLengths.Url);
        if (!errors.Any)
        {
            var otherId = await db.ProviderPrices
                .Where(f => f.ProviderId == providerId && f.Id != (priceId ?? 0)
                    && f.Service == service && f.CountryCode == countryCode && f.Plan == plan)
                .Select(f => (int?)f.Id)
                .FirstOrDefaultAsync(cancellationToken);
            if (otherId is not null)
            {
                errors.Add("plan", $"Price {otherId} already has this service, country and plan; edit that one instead.");
            }
        }

        if (errors.Any)
        {
            return WriteResult.Invalid<ProviderPriceRow>(errors);
        }

        if (row is null)
        {
            row = new ProviderPrice { ProviderId = providerId };
            db.ProviderPrices.Add(row);
        }

        row.Service = service;
        row.Plan = plan;
        row.CountryCode = countryCode;
        row.Status = status;
        row.AmountMinor = amountMinor;
        row.Currency = currency;
        row.AmountUsdMinor = amountUsdMinor;
        row.Period = period;
        row.Billing = billing;
        row.IsStartingPrice = request.IsStartingPrice ?? false;
        row.AsStated = asStated;
        row.SourceUrl = sourceUrl;
        row.VerifiedOn = request.VerifiedOn;
        row.SourceItemId = null; // manual from now on: imports leave it alone
        await db.SaveChangesAsync(cancellationToken);
        await AdminProviders.ChangedAsync(db, outputCache, providerId, now, cancellationToken);

        return WriteResult.Saved(ToRow(row), created: priceId is null);
    }

    /// <summary>Removes price <paramref name="priceId"/>; false when it does not exist or belongs to another provider.</summary>
    public static async Task<bool> DeleteAsync(
        AppDbContext db, IOutputCacheStore outputCache, int providerId, int priceId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        var deleted = await db.ProviderPrices
            .Where(f => f.Id == priceId && f.ProviderId == providerId)
            .ExecuteDeleteAsync(cancellationToken);
        if (deleted == 0)
        {
            return false;
        }

        await AdminProviders.ChangedAsync(db, outputCache, providerId, now, cancellationToken);
        return true;
    }

    /// <summary>Major units → minor units (×100); at most 2 decimals, 0 to <see cref="MaxAmount"/>.</summary>
    private static long? Minor(decimal? amount, string field, FieldErrors errors)
    {
        if (amount is not { } value)
        {
            return null;
        }

        var minor = value * 100;
        if (value < 0 || value > MaxAmount || minor != decimal.Truncate(minor))
        {
            errors.Add(field, $"Use a number from 0 to {MaxAmount:0} with at most 2 decimals.");
            return null;
        }

        return (long)minor;
    }

    private static ProviderPriceRow ToRow(ProviderPrice f) => new(
        f.Id,
        ApiEnums.Name(f.Service),
        f.Plan,
        f.CountryCode,
        ApiEnums.Name(f.Status),
        f.AmountMinor / 100m,
        f.Currency,
        f.AmountUsdMinor / 100m,
        ApiEnums.Name(f.Period),
        ApiEnums.Name(f.Billing),
        f.IsStartingPrice,
        f.AsStated,
        f.SourceUrl,
        f.VerifiedOn,
        f.SourceItemId is null);
}

/// <summary>
/// Body of <c>POST /api/admin/providers/{id}/prices</c> and <c>PUT .../prices/{priceId}</c> (and the admin prices form). PUT
/// replaces every field. Enum values are kebab-case.
/// </summary>
public sealed class ProviderPriceRequest
{
    [System.ComponentModel.Description("Required: eor (or employer-of-record), contractor-of-record, contractor-management, global-payroll or peo.")]
    public string? Service { get; set; }

    [System.ComponentModel.Description("E.g. Core, Growth; null for a single plan.")]
    public string? Plan { get; set; }

    [System.ComponentModel.Description("ISO 3166-1 alpha-2; null = global \"from\" price.")]
    public string? CountryCode { get; set; }

    [System.ComponentModel.Description("Required: published, quote-only or not-disclosed.")]
    public string? Status { get; set; }

    [System.ComponentModel.Description("Major units, e.g. 599 or 599.50 (at most 2 decimals).")]
    public decimal? Amount { get; set; }

    [System.ComponentModel.Description("ISO 4217, e.g. USD; required with an amount.")]
    public string? Currency { get; set; }

    [System.ComponentModel.Description("The amount in USD, for sorting across currencies. Ignored when currency is USD (the amount is used).")]
    public decimal? AmountUsd { get; set; }

    [System.ComponentModel.Description("per-employee-month (default), per-contractor-month or percent-of-payout.")]
    public string? Period { get; set; }

    [System.ComponentModel.Description("unknown (default), monthly or annual.")]
    public string? Billing { get; set; }

    [System.ComponentModel.Description("A \"from\" price. Default false.")]
    public bool? IsStartingPrice { get; set; }

    [System.ComponentModel.Description("The price as the vendor states it, e.g. \"$599 /mo per employee\".")]
    public string? AsStated { get; set; }

    [System.ComponentModel.Description("The vendor page that states the price.")]
    public string? SourceUrl { get; set; }

    public DateOnly? VerifiedOn { get; set; }
}

/// <summary>A price; amounts in major units. <c>manual</c>: entered by hand, never overwritten by imports.</summary>
public sealed record ProviderPriceRow(
    int Id,
    string Service,
    string? Plan,
    string? CountryCode,
    string Status,
    decimal? Amount,
    string? Currency,
    decimal? AmountUsd,
    string Period,
    string Billing,
    bool IsStartingPrice,
    string? AsStated,
    string? SourceUrl,
    DateOnly? VerifiedOn,
    bool Manual);
