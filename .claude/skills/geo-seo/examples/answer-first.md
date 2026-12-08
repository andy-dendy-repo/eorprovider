# Answer-first copy

AI answers quote one or two sentences. Make the first sentence of every page and every section quotable on its own: subject, number, unit, date.

## Good

> Deel is an Employer of Record provider headquartered in the US. EOR starts at $599 per employee per month (published, checked 1 Dec 2026) and covers 150 countries through a hybrid entity model.

> **How much does Deel cost?** Deel publishes an EOR price of $599 per employee per month, billed monthly ([source](https://www.deel.com/pricing), checked 1 Dec 2026). Annual billing is not published.

> 412 EOR providers compared on published price, country coverage and entity model. Median published price: $499 per employee per month. Data checked 8 Dec 2026.

## Bad

> In today's fast-paced global economy, companies are increasingly looking to hire talent abroad. Deel is one of many exciting solutions in this space...

> Pricing: Contact sales.   <- no number, no source, no date; say "Not published (quote only), checked 1 Dec 2026" instead.

> Deel is the best and cheapest EOR!   <- opinion without evidence; we are a neutral directory.

## Generating it in code

Build the lead from data with explicit fallbacks, in one pure function that unit tests cover:

```csharp
public static string Lead(ProviderDetails p) =>
    $"{p.Name} is an Employer of Record provider{Hq(p)}. " +
    (p.BasePriceUsd is { } price
        ? $"EOR starts at ${price} per employee per month (published, checked {p.PriceCheckedOn:d MMM yyyy})"
        : "Its EOR price is not published")
    + (p.CountriesCovered is { } n ? $" and covers {n} countries." : ".");
```
