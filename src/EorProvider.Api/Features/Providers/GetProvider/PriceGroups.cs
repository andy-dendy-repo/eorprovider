namespace EorProvider.Api.Features.Providers.GetProvider;

/// <summary>One row of the provider page pricing table: a price and the countries it applies to.</summary>
/// <param name="Service">Service name, e.g. <c>Eor</c>.</param>
/// <param name="PriceText">Price cell: the rows' shared vendor wording, else the structured amount, currency and period.</param>
/// <param name="Billing"><c>Unknown</c>, <c>Monthly</c> or <c>Annual</c>.</param>
/// <param name="IsGlobal">True for prices without a country.</param>
/// <param name="Countries">Country names ordered by name; empty when <paramref name="IsGlobal"/>.</param>
public sealed record ProviderPriceGroup(
    string Service, string PriceText, string Billing, bool IsGlobal, IReadOnlyList<string> Countries);

/// <summary>Pure grouping of <see cref="ProviderDetails.Prices"/> for the pricing table. No I/O.</summary>
public static class PriceGroups
{
    /// <summary>
    /// Groups rows with the same service, status, amount, currency, period, billing and starting-price flag. Plan is ignored.
    /// The key uses the structured fields only, not <see cref="ProviderPriceDetails.AsStated"/>. The price cell keeps the vendor
    /// wording only when every row in the group states it the same way; otherwise it is built from the structured fields, so a
    /// plan name or source-specific wording from one row never labels the whole group.
    /// Global rows (no country) form their own groups and come first, in the input order (the query sorts by service, amount).
    /// Country groups follow, ordered by service (input order), then country count descending, then price ascending;
    /// countries inside a group are ordered by name (invariant culture).
    /// </summary>
    public static IReadOnlyList<ProviderPriceGroup> Build(IReadOnlyList<ProviderPriceDetails> prices)
    {
        ArgumentNullException.ThrowIfNull(prices);

        var serviceOrder = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var price in prices)
        {
            serviceOrder.TryAdd(price.Service, serviceOrder.Count);
        }

        var global = prices
            .Where(p => p.CountryCode is null)
            .GroupBy(Key)
            .Select(g => new ProviderPriceGroup(g.Key.Service, Text(g.ToList()), g.Key.Billing, true, []));

        var byCountry = prices
            .Where(p => p.CountryCode is not null)
            .GroupBy(Key)
            .Select(g => new
            {
                First = g.First(),
                Text = Text(g.ToList()),
                Countries = g.Select(p => p.CountryName ?? p.CountryCode!)
                    .Distinct(StringComparer.Ordinal)
                    .OrderBy(name => name, StringComparer.InvariantCulture)
                    .ToList(),
            })
            .OrderBy(g => serviceOrder[g.First.Service])
            .ThenByDescending(g => g.Countries.Count)
            .ThenBy(g => g.First.AmountUsdMinor ?? g.First.AmountMinor ?? long.MaxValue)
            .Select(g => new ProviderPriceGroup(
                g.First.Service, g.Text, g.First.Billing, false, g.Countries));

        return global.Concat(byCountry).ToList();
    }

    private static string Text(List<ProviderPriceDetails> rows)
    {
        var first = rows[0];
        var sameWording = rows.All(r => string.Equals(r.AsStated, first.AsStated, StringComparison.Ordinal));
        return ProviderCopy.PriceText(sameWording ? first : first with { AsStated = null });
    }

    private static GroupKey Key(ProviderPriceDetails p) =>
        new(p.Service, p.Status, p.AmountMinor, p.Currency, p.Period, p.Billing, p.IsStartingPrice);

    private readonly record struct GroupKey(
        string Service, string Status, long? AmountMinor, string? Currency, string Period, string Billing, bool IsStartingPrice);
}
