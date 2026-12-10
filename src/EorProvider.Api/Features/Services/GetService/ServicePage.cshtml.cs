using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace EorProvider.Api.Features.Services.GetService;

/// <summary>
/// The service page at <c>/services/{slug}</c> for the services in <see cref="ServicePages.All"/>, built from <see cref="GetServiceQuery"/>.
/// Other services and unknown slugs answer 404 (rendered by the not-found page); the pre-#18 slug <c>eor</c> redirects permanently.
/// Pages with fewer than <see cref="ServicePages.MinIndexableProviders"/> providers whose own page is indexable are <c>noindex</c>.
/// </summary>
public sealed class ServicePageModel(AppDbContext db, SiteSettings site, TimeProvider clock) : PageModel
{
    /// <summary>Old slug of the employer-of-record service, still linked from outside.</summary>
    public const string LegacyEorSlug = "eor";

    public ServiceDetails Details { get; private set; } = null!;

    public ServiceText Text { get; private set; } = null!;

    public string Lead { get; private set; } = string.Empty;

    public IReadOnlyList<ServiceFaq> Faq { get; private set; } = [];

    public string CanonicalPath => Details.Page.Path;

    /// <summary>The listing filtered to this service.</summary>
    public string ListingPath => "/?service=" + Details.Page.Slug;

    public async Task<IActionResult> OnGetAsync(string slug, CancellationToken cancellationToken)
    {
        if (string.Equals(slug, LegacyEorSlug, StringComparison.OrdinalIgnoreCase))
        {
            return RedirectPermanent(ServicePages.Find("employer-of-record")!.Path);
        }

        if (ServicePages.Find(slug) is not { } page || ServiceCopy.For(page.Slug) is not { } text)
        {
            return NotFound();
        }

        Details = await GetServiceQuery.HandleAsync(db, page, cancellationToken);
        Text = text;
        var stats = Details.Stats;
        Lead = ServiceCopy.Lead(text, stats);
        Faq = ServiceCopy.Faq(text, stats, Details.Providers);

        ViewData[PageMeta.ViewDataKey] = new PageMeta(
            ServiceCopy.Title(text, stats.ProviderCount, clock.GetUtcNow().Year), ServiceCopy.Description(text, stats), CanonicalPath)
        {
            Robots = Details.IsIndexable ? PageMeta.IndexRobots : PageMeta.NoIndexRobots,
            DataUpdated = stats.DataDate,
            JsonLd = BuildJsonLd(),
        };
        return Page();
    }

    private string BuildJsonLd()
    {
        var pageUrl = site.Absolute(CanonicalPath);
        return JsonLd.Graph(
        [
            JsonLd.Node("BreadcrumbList",
                ("itemListElement", new List<object>
                {
                    JsonLd.Node("ListItem", ("position", 1), ("name", "EOR providers"), ("item", site.Absolute("/"))),
                    JsonLd.Node("ListItem", ("position", 2), ("name", Details.Page.NavName), ("item", pageUrl)),
                })),
            Details.Providers.Count == 0 ? null : JsonLd.Node("ItemList",
                ("@id", pageUrl + "#providers"),
                ("name", Text.Heading),
                ("numberOfItems", Details.Providers.Count),
                ("itemListElement", Details.Providers.Select((p, i) => JsonLd.Node("ListItem",
                    ("position", i + 1),
                    ("name", p.Name),
                    ("url", site.Absolute($"/providers/{p.Slug}")))).ToList())),
            JsonLd.Node("FAQPage",
                ("mainEntity", Faq.Select(entry => JsonLd.Node("Question",
                    ("name", entry.Question),
                    ("acceptedAnswer", JsonLd.Node("Answer", ("text", entry.Answer))))).ToList())),
        ]);
    }
}
