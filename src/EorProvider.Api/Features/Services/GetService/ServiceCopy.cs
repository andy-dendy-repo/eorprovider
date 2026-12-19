using System.Globalization;
using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Web;

namespace EorProvider.Api.Features.Services.GetService;

/// <summary>One question and its plain-text answer; the page shows it and the FAQPage JSON-LD repeats it verbatim.</summary>
public sealed record ServiceFaq(string Question, string Answer);

/// <summary>Static wording for one service page.</summary>
/// <param name="Heading">The H1.</param>
/// <param name="TitleName">The providers in a heading or sentence, e.g. "Global payroll providers".</param>
/// <param name="TitleTopic">Subject of the &lt;title&gt; and of the price-first description, with the search intent words, e.g. "Global payroll pricing".</param>
/// <param name="TitleUnit">Short unit after the lowest price in the &lt;title&gt;, e.g. "/employee".</param>
/// <param name="Name">The service in a sentence, e.g. "contractor of record (COR)".</param>
/// <param name="PriceLabel">Price noun prefix, e.g. "COR" in "a COR price".</param>
/// <param name="Unit">Unit of the compared price, e.g. "per contractor per month".</param>
/// <param name="Definition">One-sentence definition (also the answer to the "What is" question).</param>
/// <param name="WhenQuestion">Heading of the <paramref name="WhenToUse"/> section.</param>
/// <param name="WhenToUse">When the service fits, and when another one does.</param>
/// <param name="FaqWhat">"What is ...?" question.</param>
/// <param name="FaqCost">"How much does ... cost?" question.</param>
/// <param name="FaqCount">"How many ... providers are listed?" question.</param>
/// <param name="FaqDifference">Comparison with the nearest other service: question and fixed answer.</param>
public sealed record ServiceText(
    string Heading,
    string TitleName,
    string TitleTopic,
    string TitleUnit,
    string Name,
    string PriceLabel,
    string Unit,
    string Definition,
    string WhenQuestion,
    string WhenToUse,
    string FaqWhat,
    string FaqCost,
    string FaqCount,
    ServiceFaq FaqDifference);

/// <summary>
/// Pure copy for the service pages: static definitions per slug plus lead, title, description and FAQ built from
/// <see cref="ServiceStats"/>, so every number on the page comes from the database. No I/O.
/// </summary>
public static class ServiceCopy
{
    public const int MinDescriptionLength = 120;
    public const int MaxDescriptionLength = 160;
    public const int MaxTitleLength = 65;

    /// <summary>The service page whose FAQ adds the entity-model question.</summary>
    private const string EorSlug = "employer-of-record";

    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    private static readonly Dictionary<string, ServiceText> Texts = new(StringComparer.OrdinalIgnoreCase)
    {
        [EorSlug] = new(
            "Employer of Record (EOR) providers compared",
            "Employer of Record providers",
            "Employer of Record pricing",
            "/employee",
            "employer of record (EOR)",
            "EOR",
            "per employee per month",
            "An employer of record (EOR) legally employs people on your behalf in a country where you have no entity: it signs the local "
            + "employment contract, runs payroll, withholds taxes and provides statutory benefits, while you direct the day-to-day work.",
            "When should you use an employer of record?",
            "Use an employer of record to hire employees in a country before you set up your own legal entity there, for example to "
            + "test a market or to hire a small team. Once you employ many people in one country, your own entity with a payroll provider "
            + "can cost less per head.",
            "What is an employer of record (EOR)?",
            "How much does an employer of record cost?",
            "How many employer of record providers are listed?",
            new ServiceFaq(
                "What is the difference between an employer of record and a PEO?",
                "An employer of record is the sole legal employer, so you need no entity in the country. A PEO co-employs your staff: "
                + "your company stays the employer and must have its own legal entity there, while the PEO handles payroll, benefits and HR "
                + "administration.")),
        ["contractor-of-record"] = new(
            "Contractor of record (COR) providers compared",
            "Contractor of record providers",
            "Contractor of record pricing",
            "/contractor",
            "contractor of record (COR)",
            "COR",
            "per contractor per month",
            "A contractor of record (COR) engages independent contractors on your behalf: it holds the contract with the contractor, "
            + "invoices you, pays the contractor and takes contractual responsibility for classifying them correctly.",
            "When should you use a contractor of record?",
            "Use a contractor of record when you work with independent contractors abroad and want a third party to vet the "
            + "engagement, handle contracts, invoices and payments, and carry the classification risk. If the person works like an "
            + "employee (fixed hours, your direction, long term), an employer of record is the compliant route.",
            "What is a contractor of record (COR)?",
            "How much does a contractor of record cost?",
            "How many contractor of record providers are listed?",
            new ServiceFaq(
                "What is the difference between a contractor of record and an employer of record?",
                "A contractor of record engages a self-employed contractor under a service contract; an employer of record hires the "
                + "person as an employee under a local employment contract, with payroll taxes and statutory benefits.")),
        ["global-payroll"] = new(
            "Global payroll providers compared",
            "Global payroll providers",
            "Global payroll pricing",
            "/employee",
            "global payroll",
            "global payroll",
            "per employee per month",
            "Global payroll is a service that pays your employees in several countries through your own local entities: it calculates "
            + "gross-to-net pay, withholds and files income tax and social contributions, and pays salaries in local currency.",
            "When should you use global payroll?",
            "Use a global payroll provider when you already have a legal entity in each country where you employ people and want one "
            + "provider to run payroll across them. Without an entity in a country, you need an employer of record there instead.",
            "What is global payroll?",
            "How much does global payroll cost?",
            "How many global payroll providers are listed?",
            new ServiceFaq(
                "What is the difference between global payroll and an employer of record?",
                "With global payroll your own local entity is the employer and the provider only runs payroll for it. An employer of "
                + "record employs the person on its own entity, so you need no entity in the country.")),
        ["peo"] = new(
            "PEO providers compared",
            "PEO providers",
            "PEO providers",
            "/employee",
            "PEO (professional employer organization)",
            "PEO",
            "per employee per month",
            "A professional employer organization (PEO) co-employs your staff: your company stays the employer and needs its own legal "
            + "entity in the country, while the PEO takes over payroll, benefits administration and HR compliance.",
            "When should you use a PEO?",
            "Use a PEO when you have a legal entity in the country and want to outsource payroll, benefits and HR administration, "
            + "often to reach group benefit plans. PEOs are most common in the United States; without an entity, use an employer of "
            + "record instead.",
            "What is a PEO?",
            "How much does a PEO cost?",
            "How many PEO providers are listed?",
            new ServiceFaq(
                "What is the difference between a PEO and an employer of record?",
                "A PEO shares employer duties with your company, which must have its own entity in the country. An employer of record "
                + "is the sole legal employer, so you can hire where you have no entity.")),
    };

    /// <summary>The wording for a service page slug; null for services without a page.</summary>
    public static ServiceText? For(string slug) => Texts.GetValueOrDefault(slug);

    /// <summary>
    /// Answer-first lead: "19 providers list contractor of record (COR); the 12 that publish a price charge from $100 to $400 per
    /// contractor per month (median $250). Data checked 8 Dec 2026."
    /// </summary>
    public static string Lead(ServiceText text, ServiceStats stats)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(stats);
        if (stats.ProviderCount == 0)
        {
            return $"No provider in our directory lists {text.Name} yet.";
        }

        var n = stats.ProviderCount;
        var lead = $"{Providers(n)} {(n == 1 ? "lists" : "list")} {text.Name}; " + PriceClause(text, stats) + ".";
        return lead + Checked(stats);
    }

    /// <summary>
    /// Meta description (120-160 characters when the data allows): with at least 2 published prices the price-first form
    /// (<see cref="PriceFirst"/>), else the lead, else a shorter form, else cut at a word.
    /// </summary>
    public static string Description(ServiceText text, ServiceStats stats)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(stats);
        var lead = Lead(text, stats);
        var shortForm = $"{text.TitleName} compared: {Short(text, stats)}.{Checked(stats)}";
        const string LongSuffix = " Compare price, country coverage and entity model.";
        const string ShortSuffix = " Compare prices and coverage.";

        // The two suffixes close the gaps where one form is just under 120 and the other over 160 (e.g. PEO's short names).
        var candidates = new[]
        {
            PriceFirst(text, stats),
            lead,
            lead + LongSuffix,
            shortForm,
            shortForm + LongSuffix,
            shortForm + ShortSuffix,
            lead + ShortSuffix,
        };

        return candidates.FirstOrDefault(c => c is not null && c.Length is >= MinDescriptionLength and <= MaxDescriptionLength)
            ?? candidates.FirstOrDefault(c => c is not null && c.Length <= MaxDescriptionLength)
            ?? TrimToWord(shortForm, MaxDescriptionLength);
    }

    /// <summary>
    /// The first candidate that fits in <see cref="MaxTitleLength"/> characters:
    /// "{TitleTopic} ({year}): {n} compared, from {$min}{TitleUnit} | EOR Provider", the same without the site name, the same
    /// without the unit; with no published price "{TitleTopic} ({year}): {n} providers compared", with the site name if it fits.
    /// When nothing fits, the shortest form.
    /// </summary>
    public static string Title(ServiceText text, ServiceStats stats, int year)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(stats);
        var head = $"{text.TitleTopic} ({year.ToString(Invariant)}): ";
        var siteSuffix = $" | {SiteSettings.SiteName}";
        string[] candidates;
        if (stats.MinPriceUsd is { } min)
        {
            var priced = $"{head}{stats.ProviderCount.ToString(Invariant)} compared, from {Display.Usd(min)}";
            candidates = [priced + text.TitleUnit + siteSuffix, priced + text.TitleUnit, priced];
        }
        else
        {
            var plain = $"{head}{Providers(stats.ProviderCount)} compared";
            candidates = [plain + siteSuffix, plain];
        }

        return candidates.FirstOrDefault(c => c.Length <= MaxTitleLength) ?? candidates[^1];
    }

    /// <summary>The visible FAQ: definition, cost and provider count from the data, the nearest-service difference, and for EOR the entity models.</summary>
    public static IReadOnlyList<ServiceFaq> Faq(ServiceText text, ServiceStats stats, IReadOnlyCollection<ServiceProviderRow> providers)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(stats);
        ArgumentNullException.ThrowIfNull(providers);
        var faq = new List<ServiceFaq>
        {
            new(text.FaqWhat, text.Definition),
            new(text.FaqCost, CostAnswer(text, stats)),
            new(text.FaqCount, CountAnswer(text, stats)),
            text.FaqDifference,
        };

        if (ReferenceEquals(text, For(EorSlug)) && providers.Count > 0)
        {
            faq.Add(new ServiceFaq("Do employer of record providers own their local entities?", EntityAnswer(providers)));
        }

        return faq;
    }

    /// <summary>"Not published" or the dollar amount, e.g. "$599".</summary>
    public static string Price(int? priceUsd) => priceUsd is { } price ? Display.Usd(price) : "Not published";

    /// <summary>Text cut to at most <paramref name="maxLength"/> characters at a word boundary, ending with an ellipsis.</summary>
    public static string TrimToWord(string text, int maxLength)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text.Length <= maxLength)
        {
            return text;
        }

        var cut = text.LastIndexOf(' ', maxLength - 1);
        var kept = (cut > 0 ? text[..cut] : text[..(maxLength - 1)]).TrimEnd(' ', ',', '.', ';', ':', '(');
        return kept + "…";
    }

    /// <summary>
    /// Price range first, then the reason to click: "Global payroll pricing: $4-$29 per employee per month, median $19 (7 of 20
    /// providers publish a price). No paid placements. Data checked 15 Dec 2026." Null with fewer than 2 published prices.
    /// </summary>
    private static string? PriceFirst(ServiceText text, ServiceStats stats)
    {
        if (stats is not { PricedCount: >= 2, MinPriceUsd: { } min, MaxPriceUsd: { } max, MedianPriceUsd: { } median })
        {
            return null;
        }

        var n = stats.ProviderCount;
        var p = stats.PricedCount;
        var published = p == n
            ? $"all {Providers(n)} publish a price"
            : p == 1
                ? $"1 of {Providers(n)} publishes a price"
                : $"{p.ToString(Invariant)} of {Providers(n)} publish a price";
        return $"{text.TitleTopic}: {Display.Usd(min)}-{Display.Usd(max)} {text.Unit}, median {Display.Usd(median)} ({published}). "
            + "No paid placements." + Checked(stats);
    }

    private static string CostAnswer(ServiceText text, ServiceStats stats)
    {
        var n = stats.ProviderCount;
        if (n == 0)
        {
            return $"No provider in our directory lists {text.Name} yet, so there is no published price to compare.";
        }

        var answer = stats switch
        {
            { PricedCount: 0 } => n == 1
                ? $"The 1 provider listed here does not publish a {text.PriceLabel} price {text.Unit}."
                : $"None of the {Providers(n)} listed here publishes a {text.PriceLabel} price {text.Unit}.",
            { PricedCount: 1, MinPriceUsd: { } only } => n == 1
                ? $"The 1 provider listed here publishes a {text.PriceLabel} price: {Display.Usd(only)} {text.Unit}."
                : $"Only 1 of the {Providers(n)} listed here publishes a {text.PriceLabel} price: {Display.Usd(only)} {text.Unit}.",
            { MinPriceUsd: { } min, MaxPriceUsd: { } max, MedianPriceUsd: { } median } =>
                $"Published {text.PriceLabel} prices run from {Display.Usd(min)} to {Display.Usd(max)} {text.Unit}, with a median of "
                + $"{Display.Usd(median)} across the {stats.PricedCount.ToString(Invariant)} providers that publish one"
                + (stats.PricedCount == n ? "." : $"; the other {(n - stats.PricedCount).ToString(Invariant)} do not publish a price."),
            _ => string.Empty,
        };
        return answer + Checked(stats);
    }

    private static string CountAnswer(ServiceText text, ServiceStats stats)
    {
        var n = stats.ProviderCount;
        if (n == 0)
        {
            return $"None yet: no provider in our directory lists {text.Name}.";
        }

        var priced = stats.PricedCount;
        var pricedClause = n == 1
            ? (priced == 0 ? "it does not publish" : "it publishes")
            : $"{(priced == 0 ? "none" : priced.ToString(Invariant))} of them {(priced == 1 ? "publishes" : "publish")}";
        return $"{Providers(n)} in our directory {(n == 1 ? "lists" : "list")} {text.Name} as a service, and "
            + $"{pricedClause} a price {text.Unit}."
            + Checked(stats);
    }

    private static string EntityAnswer(IReadOnlyCollection<ServiceProviderRow> providers)
    {
        var owned = providers.Count(p => p.EntityModel == EntityModel.OwnedEntities);
        var partner = providers.Count(p => p.EntityModel == EntityModel.Partner);
        var hybrid = providers.Count(p => p.EntityModel == EntityModel.Hybrid);
        var aggregator = providers.Count(p => p.EntityModel == EntityModel.Aggregator);
        var unknown = providers.Count - owned - partner - hybrid - aggregator;

        (int Count, string Model)[] models =
        [
            (owned, "owned local entities"),
            (partner, "a partner network"),
            (hybrid, "a mix of owned entities and partners"),
            (aggregator, "an aggregator model"),
        ];
        var parts = new List<string>();
        foreach (var (count, model) in models)
        {
            AddPart(parts, count, model);
        }

        string answer;
        if (providers.Count == 1)
        {
            // "Of the 1 provider listed here, 1 uses ..." reads oddly: name the one provider's model directly.
            var model = models.FirstOrDefault(m => m.Count == 1).Model;
            answer = "Not always. The 1 provider listed here "
                + (model is null ? "does not publish its entity model" : "uses " + model);
        }
        else
        {
            answer = $"Not always. Of the {Providers(providers.Count)} listed here";
            answer += parts.Count == 0 ? string.Empty : ", " + Join(parts);
            if (unknown > 0)
            {
                answer += parts.Count == 0
                    ? ", none publishes its entity model"
                    : $"; {unknown.ToString(Invariant)} {(unknown == 1 ? "does" : "do")} not publish it";
            }
        }

        return answer + ". Each provider page shows its entity model and, where published, the countries it serves through its own entities.";
    }

    private static void AddPart(List<string> parts, int count, string model)
    {
        if (count > 0)
        {
            parts.Add($"{count.ToString(Invariant)} {(count == 1 ? "uses" : "use")} {model}");
        }
    }

    private static string Join(List<string> parts) =>
        parts.Count == 1 ? parts[0] : string.Join(", ", parts.Take(parts.Count - 1)) + " and " + parts[^1];

    private static string PriceClause(ServiceText text, ServiceStats stats) => stats switch
    {
        { PricedCount: 0 } => stats.ProviderCount == 1 ? "its price is not published" : "their prices are not published",
        { PricedCount: 1, MinPriceUsd: { } only } => $"1 publishes a price: {Display.Usd(only)} {text.Unit}",
        { MinPriceUsd: { } min, MaxPriceUsd: { } max, MedianPriceUsd: { } median } =>
            (stats.PricedCount == stats.ProviderCount ? $"all {stats.PricedCount.ToString(Invariant)} publish a price, from " : $"the {stats.PricedCount.ToString(Invariant)} that publish a price charge from ")
            + $"{Display.Usd(min)} to {Display.Usd(max)} {text.Unit} (median {Display.Usd(median)})",
        _ => string.Empty,
    };

    private static string Short(ServiceText text, ServiceStats stats) => stats switch
    {
        { ProviderCount: 0 } => "no providers listed yet",
        { PricedCount: 0 } => $"{Providers(stats.ProviderCount)}, {(stats.ProviderCount == 1 ? "price" : "prices")} not published",
        { PricedCount: 1, MinPriceUsd: { } only } => $"{Providers(stats.ProviderCount)}, 1 published price of {Display.Usd(only)} {text.Unit}",
        { MinPriceUsd: { } min, MaxPriceUsd: { } max, MedianPriceUsd: { } median } =>
            $"{Providers(stats.ProviderCount)}, prices {Display.Usd(min)}-{Display.Usd(max)} {text.Unit} (median {Display.Usd(median)})",
        _ => Providers(stats.ProviderCount),
    };

    private static string Checked(ServiceStats stats) =>
        stats.DataDate is { } date ? $" Data checked {Display.Date(date)}." : string.Empty;

    private static string Providers(int count) => $"{count.ToString(Invariant)} {(count == 1 ? "provider" : "providers")}";
}
