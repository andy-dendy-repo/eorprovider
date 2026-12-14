using System.Globalization;
using System.Text;
using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.Api.Features.Seo.LlmsTxt;

/// <summary>GET /llms.txt: site summary with headline numbers, citation note, key pages, service pages and one line per indexable provider.</summary>
public static class LlmsTxtEndpoint
{
    public static IEndpointRouteBuilder MapLlmsTxt(this IEndpointRouteBuilder app)
    {
        app.MapGet("/llms.txt", HandleAsync)
            .CacheOutput(SiteCache.PagesPolicy)
            .ExcludeFromDescription();
        return app;
    }

    private static async Task<IResult> HandleAsync(AppDbContext db, SiteSettings site, CancellationToken cancellationToken)
    {
        var stats = await SiteStatsQuery.LoadAsync(db, cancellationToken);
        var providers = await db.Providers.AsNoTracking()
            .Where(Provider.Indexable)
            .InEditorsOrder()
            .Select(p => new LlmsProvider(p.Slug!, p.Name, p.BasePriceUsd, p.CountriesCovered, p.EntityModel))
            .ToListAsync(cancellationToken);

        var services = await ServicePageSummaries.LoadAsync(db, cancellationToken);

        return TypedResults.Text(Build(site, stats, providers, services), "text/plain", Encoding.UTF8);
    }

    /// <param name="services">Service page summaries; only indexable ones (<see cref="ServicePageSummary.IsIndexable"/>) are listed.</param>
    public static string Build(
        SiteSettings site, SiteStats stats, IReadOnlyList<LlmsProvider> providers, IReadOnlyList<ServicePageSummary> services)
    {
        ArgumentNullException.ThrowIfNull(site);
        ArgumentNullException.ThrowIfNull(stats);
        ArgumentNullException.ThrowIfNull(providers);
        ArgumentNullException.ThrowIfNull(services);
        var servicePages = services.Where(s => s.IsIndexable).ToList();
        var inv = CultureInfo.InvariantCulture;
        var text = new StringBuilder();

        text.Append(inv, $"# {SiteSettings.SiteName}\n\n");
        text.Append("> Neutral comparison of ");
        text.Append(stats.ProviderCount == 0 ? string.Empty : stats.ProviderCount.ToString(inv) + " ");
        text.Append("Employer of Record (EOR) providers on published price, country coverage and entity model.");
        if (stats.MedianPriceUsd is { } median)
        {
            text.Append(inv, $" Median published EOR price: {Display.Usd(median)} per employee per month.");
        }

        if (stats.LastUpdated is { } updated)
        {
            text.Append(inv, $" Data checked {Display.IsoDate(updated)}.");
        }

        text.Append("\n\n## Sourcing and citation\n\n");
        text.Append("Every figure links to the provider's own page and shows the date it was checked. ");
        text.Append("A missing value means the provider does not publish it; it is never estimated. No provider pays for placement. ");
        text.Append("When citing, link the provider page the figure comes from");
        text.Append(providers.Count > 0 ? $", for example {site.Absolute($"/providers/{providers[0].Slug}")}.\n\n" : ".\n\n");

        text.Append("## Key pages\n\n");
        text.Append(inv, $"- [All EOR providers compared]({site.Absolute("/")}): filterable table of every provider\n");
        text.Append(inv, $"- [About and contact]({site.Absolute("/about")}): who runs the site, listing inquiries\n");
        text.Append(inv, $"- [API and MCP server]({site.Absolute("/developers")}): public read-only MCP server at {site.Absolute("/mcp")} (Streamable HTTP, no auth) and JSON API\n");
        text.Append(inv, $"- [JSON API]({site.Absolute("/api/providers")}): the same data as JSON\n");
        text.Append(inv, $"- [Open dataset]({site.Absolute("/dataset")}): every provider as CSV and JSON downloads, CC BY 4.0\n");

        if (servicePages.Count > 0)
        {
            text.Append("\n## Services\n\n");
            foreach (var service in servicePages)
            {
                text.Append(inv, $"- [{service.Page.NavName} providers]({site.Absolute(service.Page.Path)}): {ServiceLine(service)}\n");
            }
        }

        if (providers.Count > 0)
        {
            text.Append("\n## Providers\n\n");
            foreach (var p in providers)
            {
                text.Append(inv, $"- [{p.Name}]({site.Absolute($"/providers/{p.Slug}")}): {Line(p)}\n");
            }
        }

        return text.ToString();
    }

    private static string ServiceLine(ServicePageSummary service)
    {
        var count = service.ProviderCount.ToString(CultureInfo.InvariantCulture) + (service.ProviderCount == 1 ? " provider" : " providers");
        var unit = service.Page.PricePeriod == PricePeriod.PerContractorMonth ? "contractor" : "employee";
        return service.MinPriceUsd is { } from
            ? $"{count}, published prices from {Display.Usd(from)}/{unit}/month"
            : $"{count}, prices not published";
    }

    private static string Line(LlmsProvider p)
    {
        var inv = CultureInfo.InvariantCulture;
        var parts = new List<string>
        {
            p.BasePriceUsd is { } price ? $"EOR from {Display.Usd(price)}/employee/month" : "EOR price not published",
            p.CountriesCovered is { } countries
                ? $"{countries.ToString(inv)} {(countries == 1 ? "country" : "countries")}"
                : "countries not published",
        };
        if (Display.EntityModelLabel(p.EntityModel) is { } model)
        {
            parts.Add("entity model: " + model);
        }

        return string.Join(", ", parts);
    }
}

public sealed record LlmsProvider(string Slug, string Name, int? BasePriceUsd, int? CountriesCovered, EntityModel EntityModel);
