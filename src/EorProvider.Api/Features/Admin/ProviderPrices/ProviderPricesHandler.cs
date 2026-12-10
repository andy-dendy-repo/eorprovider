using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.Api.Features.Admin.ProviderPrices;

/// <summary>
/// Lists, adds, updates and deletes a provider's prices. Shared by the admin API and the Prices tab. Rows written here are
/// manual (<c>SourceItemId</c> null), so imports never overwrite them. <c>BasePriceUsd</c> is not recomputed (a core field).
/// </summary>
public static class ProviderPricesHandler
{
    public static async Task<AdminResult<IReadOnlyList<PriceRow>>> ListAsync(AppDbContext db, int id, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        if (!await db.Providers.IgnoreQueryFilters().AnyAsync(p => p.Id == id, cancellationToken))
        {
            return AdminResult.NotFound<IReadOnlyList<PriceRow>>();
        }

        var prices = await db.ProviderPrices.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.ProviderId == id)
            .ToListAsync(cancellationToken);
        IReadOnlyList<PriceRow> rows = prices
            .OrderBy(p => p.Service)
            .ThenBy(p => p.CountryCode is not null)
            .ThenBy(p => p.CountryCode, StringComparer.Ordinal)
            .ThenBy(p => p.Plan, StringComparer.OrdinalIgnoreCase)
            .ThenBy(p => p.Id)
            .Select(ToRow)
            .ToList();
        return AdminResult.Ok(rows);
    }

    public static async Task<AdminResult<PriceRow>> AddAsync(
        AppDbContext db, IOutputCacheStore outputCache, TimeProvider clock, int id, PriceInput? input, CancellationToken cancellationToken)
    {
        var provider = await AdminWrites.FindProviderAsync(db, id, cancellationToken);
        if (provider is null)
        {
            return AdminResult.NotFound<PriceRow>();
        }

        var price = new ProviderPrice { ProviderId = id };
        var invalid = await ApplyAsync(db, price, input, cancellationToken);
        if (invalid is not null)
        {
            return invalid;
        }

        db.ProviderPrices.Add(price);
        await AdminWrites.SaveAsync(db, provider, outputCache, clock, cancellationToken);
        return AdminResult.Ok(ToRow(price));
    }

    public static async Task<AdminResult<PriceRow>> UpdateAsync(
        AppDbContext db,
        IOutputCacheStore outputCache,
        TimeProvider clock,
        int id,
        int priceId,
        PriceInput? input,
        CancellationToken cancellationToken)
    {
        var provider = await AdminWrites.FindProviderAsync(db, id, cancellationToken);
        var price = provider is null
            ? null
            : await db.ProviderPrices.IgnoreQueryFilters().FirstOrDefaultAsync(p => p.Id == priceId && p.ProviderId == id, cancellationToken);
        if (provider is null || price is null)
        {
            return AdminResult.NotFound<PriceRow>();
        }

        var invalid = await ApplyAsync(db, price, input, cancellationToken);
        if (invalid is not null)
        {
            return invalid;
        }

        await AdminWrites.SaveAsync(db, provider, outputCache, clock, cancellationToken);
        return AdminResult.Ok(ToRow(price));
    }

    public static async Task<AdminResult<int>> DeleteAsync(
        AppDbContext db, IOutputCacheStore outputCache, TimeProvider clock, int id, int priceId, CancellationToken cancellationToken)
    {
        var provider = await AdminWrites.FindProviderAsync(db, id, cancellationToken);
        var price = provider is null
            ? null
            : await db.ProviderPrices.IgnoreQueryFilters().FirstOrDefaultAsync(p => p.Id == priceId && p.ProviderId == id, cancellationToken);
        if (provider is null || price is null)
        {
            return AdminResult.NotFound<int>();
        }

        db.ProviderPrices.Remove(price);
        await AdminWrites.SaveAsync(db, provider, outputCache, clock, cancellationToken);
        return AdminResult.Ok(priceId);
    }

    /// <summary>Validates <paramref name="input"/> and copies it onto <paramref name="price"/>; returns the errors, or null when applied.</summary>
    private static async Task<AdminResult<PriceRow>?> ApplyAsync(
        AppDbContext db, ProviderPrice price, PriceInput? input, CancellationToken cancellationToken)
    {
        if (input is null)
        {
            return AdminResult.Invalid<PriceRow>("body", "A JSON body is required.");
        }

        var errors = new AdminErrors();
        var service = errors.EnumValue<ServiceKind>(input.Service, "service");
        var plan = errors.Text(input.Plan, "plan", FieldLengths.Plan);
        var country = errors.Text(input.CountryCode, "countryCode", FieldLengths.CountryCode)?.ToUpperInvariant();
        var status = errors.EnumValue<PriceStatus>(input.Status, "status");
        errors.Range(input.AmountMinor, "amountMinor", 0, long.MaxValue);
        var currency = errors.Currency(input.Currency, "currency");
        errors.Range(input.AmountUsdMinor, "amountUsdMinor", 0, long.MaxValue);
        var period = errors.EnumValue(input.Period, "period", PricePeriod.PerEmployeeMonth);
        var billing = errors.EnumValue(input.Billing, "billing", BillingCycle.Unknown);
        var asStated = errors.Text(input.AsStated, "asStated", FieldLengths.AsStated);
        var sourceUrl = errors.Url(input.SourceUrl, "sourceUrl", FieldLengths.Url);
        if (country is not null && !await AdminWrites.CountryExistsAsync(db, country, cancellationToken))
        {
            errors.Add("countryCode", "Unknown country. Use an ISO 3166-1 alpha-2 code, e.g. DE.");
        }

        if (service is { } kind && !errors.Any)
        {
            var samePlan = (await db.ProviderPrices.IgnoreQueryFilters().AsNoTracking()
                    .Where(p => p.ProviderId == price.ProviderId && p.Id != price.Id && p.Service == kind && p.CountryCode == country)
                    .Select(p => p.Plan)
                    .ToListAsync(cancellationToken))
                .Exists(other => string.Equals(other, plan, StringComparison.OrdinalIgnoreCase));
            if (samePlan)
            {
                errors.Add("plan", "This provider already has a price for this service, country and plan; edit that one instead.");
            }
        }

        if (errors.Any)
        {
            return AdminResult.Invalid<PriceRow>(errors.Result);
        }

        price.Service = service!.Value;
        price.Plan = plan;
        price.CountryCode = country;
        price.Status = status!.Value;
        price.AmountMinor = input.AmountMinor;
        price.Currency = currency;
        price.AmountUsdMinor = input.AmountUsdMinor;
        price.Period = period;
        price.Billing = billing;
        price.IsStartingPrice = input.IsStartingPrice;
        price.AsStated = asStated;
        price.SourceUrl = sourceUrl;
        price.VerifiedOn = input.VerifiedOn;
        price.SourceItemId = null; // manual from now on: imports never overwrite it
        return null;
    }

    private static PriceRow ToRow(ProviderPrice p) => new(
        p.Id,
        p.Service.ToString(),
        p.Plan,
        p.CountryCode,
        p.Status.ToString(),
        p.AmountMinor,
        p.Currency,
        p.AmountUsdMinor,
        p.Period.ToString(),
        p.Billing.ToString(),
        p.IsStartingPrice,
        p.AsStated,
        p.SourceUrl,
        p.VerifiedOn,
        p.SourceItemId);
}
