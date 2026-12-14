using System.Text;
using System.Xml.Linq;
using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.Api.Features.Seo.Sitemap;

/// <summary>
/// GET /sitemap.xml: the listing, the About, developers and contact pages, the open dataset page (dated like the listing) (not the contact thank-you page), the service pages with enough providers whose own page is
/// indexable (<see cref="ServicePages.MinIndexableProviders"/>) and every indexable provider page. <c>lastmod</c> is the date the data changed
/// (never the request time); pages without a data date have no <c>lastmod</c>.
/// </summary>
public static class SitemapEndpoint
{
    private static readonly XNamespace Ns = "http://www.sitemaps.org/schemas/sitemap/0.9";

    public static IEndpointRouteBuilder MapSitemap(this IEndpointRouteBuilder app)
    {
        app.MapGet("/sitemap.xml", HandleAsync)
            .CacheOutput(SiteCache.PagesPolicy)
            .ExcludeFromDescription();
        return app;
    }

    private static async Task<IResult> HandleAsync(AppDbContext db, SiteSettings site, CancellationToken cancellationToken)
    {
        // DateTimeOffset cannot be ordered or aggregated in SQLite: load the rows and reduce in memory.
        var providers = await db.Providers.AsNoTracking()
            .Where(Provider.Indexable)
            .OrderBy(p => p.Slug)
            .Select(p => new { Slug = p.Slug!, p.UpdatedAt })
            .ToListAsync(cancellationToken);
        var allUpdated = await db.Providers.AsNoTracking().Select(p => p.UpdatedAt).ToListAsync(cancellationToken);

        var dataUpdated = allUpdated.Count == 0 ? (DateOnly?)null : Display.UtcDate(allUpdated.Max());
        var urls = new List<SitemapUrl>
        {
            new("/", dataUpdated),
            new("/about", null),
            new("/developers", null),
            new("/contact", null),
            new("/dataset", dataUpdated),
        };
        var services = await ServicePageSummaries.LoadAsync(db, cancellationToken);
        urls.AddRange(services.Where(s => s.IsIndexable).Select(s => new SitemapUrl(s.Page.Path, s.LastUpdated)));
        urls.AddRange(providers.Select(p => new SitemapUrl($"/providers/{p.Slug}", Display.UtcDate(p.UpdatedAt))));

        return TypedResults.Text(Build(site, urls), "application/xml", Encoding.UTF8);
    }

    /// <summary>The sitemap XML for site paths with optional last-modified dates.</summary>
    public static string Build(SiteSettings site, IEnumerable<SitemapUrl> urls)
    {
        ArgumentNullException.ThrowIfNull(site);
        ArgumentNullException.ThrowIfNull(urls);
        var document = new XDocument(
            new XDeclaration("1.0", "UTF-8", null),
            new XElement(Ns + "urlset", urls.Select(url => new XElement(Ns + "url",
                new XElement(Ns + "loc", site.Absolute(url.Path)),
                url.LastModified is { } date ? new XElement(Ns + "lastmod", Display.IsoDate(date)) : null))));
        return document.Declaration + Environment.NewLine + document.ToString(SaveOptions.DisableFormatting);
    }
}

/// <param name="Path">Site path, e.g. <c>/providers/deel</c>.</param>
public sealed record SitemapUrl(string Path, DateOnly? LastModified);
