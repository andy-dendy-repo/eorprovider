using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.Api.Features.Providers.GetProvider;

/// <summary>
/// The data sheet at <c>/providers/{slug}</c>, built from <see cref="GetProviderQuery"/> (same as GET /api/providers/{slug}).
/// Unknown slugs answer 404 (rendered by the not-found page). Pages without a price and a country count are <c>noindex</c>.
/// </summary>
public sealed class ProviderPageModel(AppDbContext db, SiteSettings site, TimeProvider clock) : PageModel
{
    public ProviderDetails Provider { get; private set; } = null!;

    public string Lead { get; private set; } = string.Empty;

    /// <summary>The editor-written description's paragraphs (<see cref="ProviderCopy.Paragraphs"/>); empty → the page shows <see cref="Lead"/>.</summary>
    public IReadOnlyList<string> DescriptionParagraphs { get; private set; } = [];

    public IReadOnlyList<ProviderFaq> Faq { get; private set; } = [];

    /// <summary>Pricing table rows: identical prices grouped across countries (see <see cref="PriceGroups.Build"/>).</summary>
    public IReadOnlyList<ProviderPriceGroup> PriceGroups { get; private set; } = [];

    /// <summary>Names of the provider's services, in display order.</summary>
    public IReadOnlyList<string> ServiceNames { get; private set; } = [];

    /// <summary>Latest fact check date, else the provider's last update.</summary>
    public DateOnly LastChecked { get; private set; }

    public string CanonicalPath => $"/providers/{Provider.Slug}";

    public async Task<IActionResult> OnGetAsync(string slug, CancellationToken cancellationToken)
    {
        var provider = await GetProviderQuery.HandleAsync(db, slug, cancellationToken);
        if (provider is null)
        {
            return NotFound();
        }

        Provider = provider;
        var serviceSlugs = provider.Services;
        ServiceNames = await db.Services.AsNoTracking()
            .Where(s => serviceSlugs.Contains(s.Slug))
            .OrderBy(s => s.SortOrder)
            .Select(s => s.Name)
            .ToListAsync(cancellationToken);
        Lead = ProviderCopy.Lead(
            provider.Name, provider.HeadquartersCountry, provider.HeadquartersCountryName, provider.BasePriceUsd, provider.BasePriceCheckedOn, provider.CountriesCovered);
        // Admin-written page copy only: not part of ProviderDetails, so the public API, MCP and JSON-LD stay unchanged.
        var description = await db.Providers.AsNoTracking()
            .Where(p => p.Slug == provider.Slug)
            .Select(p => p.Description)
            .FirstOrDefaultAsync(cancellationToken);
        DescriptionParagraphs = ProviderCopy.Paragraphs(description);
        Faq = ProviderCopy.Faq(provider);
        PriceGroups = GetProvider.PriceGroups.Build(provider.Prices);
        var checkedDates = provider.Prices.Select(p => p.VerifiedOn)
            .Concat(provider.Terms.Select(t => t.VerifiedOn))
            .Concat(provider.Ratings.Select(r => r.VerifiedOn))
            .OfType<DateOnly>()
            .ToList();
        LastChecked = checkedDates.Count > 0 ? checkedDates.Max() : Display.UtcDate(provider.UpdatedAt);

        ViewData[PageMeta.ViewDataKey] = new PageMeta(
            ProviderCopy.Title(provider.Name, clock.GetUtcNow().Year), ProviderCopy.Description(
                provider.Name, provider.HeadquartersCountry, provider.HeadquartersCountryName, provider.BasePriceUsd,
                provider.BasePriceCheckedOn, provider.CountriesCovered), CanonicalPath)
        {
            Robots = Domain.Provider.IsIndexable(provider.BasePriceUsd, provider.CountriesCovered) ? PageMeta.IndexRobots : PageMeta.NoIndexRobots,
            DataUpdated = Display.UtcDate(provider.UpdatedAt),
            JsonLd = BuildJsonLd(),
        };
        return Page();
    }

    private string BuildJsonLd()
    {
        var page = site.Absolute(CanonicalPath);
        var orgId = page + "#org";
        var p = Provider;

        return JsonLd.Graph(
        [
            JsonLd.Node("BreadcrumbList",
                ("itemListElement", new List<object>
                {
                    JsonLd.Node("ListItem", ("position", 1), ("name", "EOR providers"), ("item", site.Absolute("/"))),
                    JsonLd.Node("ListItem", ("position", 2), ("name", p.Name), ("item", page)),
                })),
            JsonLd.Node("Organization",
                ("@id", orgId),
                ("name", p.Name),
                ("url", Display.HttpUrl(p.Website)),
                ("foundingDate", p.FoundedYear?.ToString(System.Globalization.CultureInfo.InvariantCulture)),
                ("address", p.HeadquartersCountry is { } hq ? JsonLd.Node("PostalAddress", ("addressCountry", hq)) : null)),
            p.BasePriceUsd is not { } price ? null : JsonLd.Node("Service",
                ("name", "Employer of Record"),
                ("serviceType", "Employer of Record"),
                ("provider", new Dictionary<string, object?> { ["@id"] = orgId }),
                ("offers", JsonLd.Node("Offer",
                    ("price", price),
                    ("priceCurrency", "USD"),
                    ("priceSpecification", JsonLd.Node("UnitPriceSpecification",
                        ("price", price),
                        ("priceCurrency", "USD"),
                        ("unitText", "per employee per month"),
                        ("referenceQuantity", JsonLd.Node("QuantitativeValue", ("value", 1), ("unitCode", "MON")))))))),
            Faq.Count == 0 ? null : JsonLd.Node("FAQPage",
                ("mainEntity", Faq.Select(entry => JsonLd.Node("Question",
                    ("name", entry.Question),
                    ("acceptedAnswer", JsonLd.Node("Answer", ("text", entry.Answer))))).ToList())),
        ]);
    }
}
