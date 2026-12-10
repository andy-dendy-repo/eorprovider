namespace EorProvider.Api.Domain;

/// <summary>Pure price arithmetic shared by the listing, service pages, the sitemap and llms.txt, so they show the same numbers.</summary>
public static class PriceRules
{
    /// <summary>US cents of a price row: the converted amount, else the amount when it is in USD.</summary>
    public static long? UsdMinor(long? amountUsdMinor, long? amountMinor, string? currency) =>
        amountUsdMinor ?? (currency == "USD" ? amountMinor : null);

    /// <summary>Whole US dollars, rounded up (as for <see cref="Provider.BasePriceUsd"/>).</summary>
    public static int WholeUsd(long usdMinor) => (int)Math.Min(int.MaxValue, Math.Ceiling(usdMinor / 100m));

    /// <summary>Median rounded to whole dollars (midpoint away from zero); null for an empty list.</summary>
    public static int? Median(IReadOnlyCollection<int> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (values.Count == 0)
        {
            return null;
        }

        var sorted = values.Order().ToArray();
        var middle = sorted.Length / 2;
        return sorted.Length % 2 == 1
            ? sorted[middle]
            : (int)Math.Round(((long)sorted[middle - 1] + sorted[middle]) / 2m, MidpointRounding.AwayFromZero);
    }
}
