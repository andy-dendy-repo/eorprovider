using System.Globalization;
using System.Text.RegularExpressions;
using EorProvider.Api.Infrastructure.Web;

namespace EorProvider.Api.Features.Providers.GetProvider;

/// <summary>One question and its plain-text answer; the page shows it and the FAQPage JSON-LD repeats it verbatim.</summary>
public sealed record ProviderFaq(string Question, string Answer);

/// <summary>Pure, data-driven copy for the provider page: lead, title, description, FAQ and labels. No I/O.</summary>
public static partial class ProviderCopy
{
    public const int MaxDescriptionLength = 160;
    public const int MaxTitleLength = 65;

    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    /// <summary>Country codes whose names read with "the" in a sentence ("headquartered in the United States").</summary>
    private static readonly HashSet<string> CountriesWithArticle = ["US", "GB", "NL", "AE", "PH", "BS", "GM", "DO", "MV", "KY", "CF", "CK", "FO", "FK", "MH", "SB", "TC", "VA", "VG", "VI", "UM"];

    /// <summary>
    /// The paragraphs of an editor-written plain-text description: split on blank lines, each trimmed, empty ones dropped.
    /// Null or blank → no paragraphs (the page shows <see cref="Lead"/>). The page HTML-encodes them.
    /// </summary>
    public static IReadOnlyList<string> Paragraphs(string? description) =>
        string.IsNullOrWhiteSpace(description)
            ? []
            : ParagraphBreak().Split(description.ReplaceLineEndings("\n"))
                .Select(paragraph => paragraph.Trim())
                .Where(paragraph => paragraph.Length > 0)
                .ToList();

    /// <summary>
    /// "{Name} is an Employer of Record provider headquartered in {country}. EOR starts at ${price} per employee per month
    /// (checked {date}) and covers {n} countries." Unknown parts are left out; a missing price reads "Its EOR price is not published."
    /// </summary>
    /// <param name="headquartersCountry">ISO alpha-2 code (decides "the").</param>
    /// <param name="headquartersCountryName">English name shown; the code when null.</param>
    public static string Lead(
        string name, string? headquartersCountry, string? headquartersCountryName, int? basePriceUsd, DateOnly? priceCheckedOn,
        int? countriesCovered)
    {
        ArgumentNullException.ThrowIfNull(name);
        var lead = headquartersCountry is { Length: > 0 } hq
            ? $"{name} is an Employer of Record provider headquartered in {CountryInSentence(hq, headquartersCountryName ?? hq)}."
            : $"{name} is an Employer of Record provider.";

        var coverage = countriesCovered is { } n ? $"{n.ToString(Invariant)} {(n == 1 ? "country" : "countries")}" : null;
        if (basePriceUsd is { } price)
        {
            var checkedOn = priceCheckedOn is { } date ? $" (checked {Display.Date(date)})" : string.Empty;
            lead += $" EOR starts at {Display.Usd(price)} per employee per month{checkedOn}";
            lead += coverage is null ? "." : $" and covers {coverage}.";
        }
        else
        {
            lead += " Its EOR price is not published.";
            if (coverage is not null)
            {
                lead += $" It covers {coverage}.";
            }
        }

        return lead;
    }

    /// <summary>
    /// Meta description (at most 160 characters): the lead; when too long, the lead without the headquarters part; when still
    /// too long, cut at a word boundary with an ellipsis.
    /// </summary>
    public static string Description(
        string name, string? headquartersCountry, string? headquartersCountryName, int? basePriceUsd, DateOnly? priceCheckedOn,
        int? countriesCovered)
    {
        var lead = Lead(name, headquartersCountry, headquartersCountryName, basePriceUsd, priceCheckedOn, countriesCovered);
        if (lead.Length <= MaxDescriptionLength)
        {
            return lead;
        }

        var shorter = Lead(name, null, null, basePriceUsd, priceCheckedOn, countriesCovered);
        return shorter.Length <= MaxDescriptionLength ? shorter : TrimToWord(shorter, MaxDescriptionLength);
    }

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

    /// <summary>"{Name} EOR pricing and coverage ({year}) | EOR Provider"; the site suffix is dropped when longer than 65 characters.</summary>
    public static string Title(string name, int year)
    {
        var title = $"{name} EOR pricing and coverage ({year.ToString(Invariant)})";
        var full = $"{title} | {SiteSettings.SiteName}";
        return full.Length <= MaxTitleLength ? full : title;
    }

    /// <summary>Questions answerable from the data only.</summary>
    public static IReadOnlyList<ProviderFaq> Faq(ProviderDetails provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        var name = provider.Name;
        var faq = new List<ProviderFaq>();

        if (provider.BasePriceUsd is { } price)
        {
            var checkedOn = provider.BasePriceCheckedOn is { } date ? $" (checked {Display.Date(date)})" : string.Empty;
            faq.Add(new ProviderFaq(
                $"How much does {name} cost?",
                $"{name} publishes an EOR price from {Display.Usd(price)} per employee per month{checkedOn}."));
        }

        if (provider.CountriesCovered is { } countries)
        {
            var owned = provider.Countries.Count(c => c.Coverage == "OwnedEntity");
            var answer = $"{name} says it covers {countries.ToString(Invariant)} {(countries == 1 ? "country" : "countries")}.";
            if (owned > 0)
            {
                answer += owned == 1
                    ? " 1 of the countries it lists is served through its own entity."
                    : $" {owned.ToString(Invariant)} of the countries it lists are served through its own entities.";
            }

            faq.Add(new ProviderFaq($"How many countries does {name} cover?", answer));
        }

        if (OwnedEntitiesAnswer(provider) is { } entities)
        {
            faq.Add(new ProviderFaq($"Does {name} own its local entities?", entities));
        }

        if (DepositAnswer(provider) is { } deposit)
        {
            faq.Add(new ProviderFaq($"Does {name} require a deposit?", deposit));
        }

        return faq;
    }

    public static string TermName(string kind) => kind switch
    {
        "Deposit" => "Deposit",
        "SetupFee" => "Setup fee",
        "OffboardingFee" => "Offboarding fee",
        "FxMarkup" => "FX markup",
        "MinimumTerm" => "Minimum term",
        "NoticePeriod" => "Notice period",
        "MinimumHeadcount" => "Minimum headcount",
        "EarlyExitCharge" => "Early exit charge",
        "TransferToOwnEntity" => "Transfer to own entity",
        "VisaSponsorship" => "Visa sponsorship",
        "LabourLeasingLicence" => "Labour leasing licence",
        "OnboardingTime" => "Onboarding time",
        _ => kind,
    };

    public static string TermStatus(string status) => status switch
    {
        "NotPublished" => "Not published",
        "Charged" => "Charged",
        "None" => "None",
        "Offered" => "Offered",
        "NotOffered" => "Not offered",
        _ => status,
    };

    public static string Billing(string billing) => billing switch
    {
        "Monthly" => "Monthly",
        "Annual" => "Annual",
        _ => "Not published",
    };

    public static string Coverage(string coverage) => coverage switch
    {
        "OwnedEntity" => "Owned entity",
        "Partner" => "Partner",
        _ => "Not published",
    };

    /// <summary>Price cell: the vendor's own wording when stored, else the amount, currency and period; quote-only rows say so.</summary>
    public static string PriceText(ProviderPriceDetails price)
    {
        ArgumentNullException.ThrowIfNull(price);
        if (!string.IsNullOrWhiteSpace(price.AsStated))
        {
            return price.AsStated;
        }

        if (price.Status == "QuoteOnly")
        {
            return "Quote only";
        }

        if (price.Status != "Published" || price.AmountMinor is not { } minor)
        {
            return "Not published";
        }

        var amount = (minor / 100m).ToString(minor % 100 == 0 ? "N0" : "N2", Invariant);
        var from = price.IsStartingPrice ? "From " : string.Empty;
        return price.Period switch
        {
            "PercentOfPayout" => $"{from}{amount}% of payout",
            "PerContractorMonth" => $"{from}{amount} {price.Currency} per contractor per month",
            _ => $"{from}{amount} {price.Currency} per employee per month",
        };
    }

    /// <summary>Country <paramref name="name"/> for a sentence, with "the" where English needs it (decided by <paramref name="code"/>).</summary>
    public static string CountryInSentence(string code, string name)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(name);
        return CountriesWithArticle.Contains(code.ToUpperInvariant()) ? "the " + name : name;
    }

    private static string? OwnedEntitiesAnswer(ProviderDetails provider)
    {
        var name = provider.Name;
        var model = provider.EntityModel switch
        {
            "OwnedEntities" => $"Yes. {name} employs workers through its own local entities",
            "Hybrid" => $"Partly. {name} uses a mix of its own local entities and partner entities",
            "Partner" => $"No. {name} employs workers through partner entities",
            "Aggregator" => $"No. {name} works through a network of partner EOR providers",
            _ => null,
        };

        if (provider.OwnedEntities is { } owned)
        {
            var count = $"owned entities in {owned.ToString(Invariant)} {(owned == 1 ? "country" : "countries")}";
            return model is null ? $"{name} reports {count}." : $"{model} and reports {count}.";
        }

        return model is null ? null : model + ".";
    }

    private static string? DepositAnswer(ProviderDetails provider)
    {
        var deposit = provider.Terms.FirstOrDefault(t => t.Kind == "Deposit");
        var text = deposit?.Text?.Trim().TrimEnd('.');
        return deposit?.Status switch
        {
            "Charged" => string.IsNullOrEmpty(text)
                ? $"Yes. {provider.Name} requires a deposit."
                : $"Yes. {provider.Name} requires a deposit: {text}.",
            "None" or "NotOffered" => $"No. {provider.Name} states that it does not require a deposit.",
            _ => null,
        };
    }

    /// <summary>A blank line: a line break, optional whitespace-only lines, another line break.</summary>
    [GeneratedRegex(@"\n[ \t]*\n\s*", RegexOptions.CultureInvariant)]
    private static partial Regex ParagraphBreak();
}
