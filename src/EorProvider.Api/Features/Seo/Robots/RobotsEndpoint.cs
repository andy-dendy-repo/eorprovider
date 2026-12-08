using System.Text;
using EorProvider.Api.Infrastructure.Web;

namespace EorProvider.Api.Features.Seo.Robots;

/// <summary>GET /robots.txt: allow everyone (AI search and training bots named explicitly), block only Swagger, point to the sitemap.</summary>
public static class RobotsEndpoint
{
    public static IEndpointRouteBuilder MapRobots(this IEndpointRouteBuilder app)
    {
        app.MapGet("/robots.txt", (SiteSettings site) => TypedResults.Text(Content(site.BaseUrl), "text/plain", Encoding.UTF8))
            .CacheOutput(SiteCache.PagesPolicy)
            .ExcludeFromDescription();
        return app;
    }

    /// <summary>The robots.txt body for a base URL without trailing slash.</summary>
    public static string Content(string baseUrl)
    {
        var host = Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri) ? uri.Host : baseUrl;
        return $"""
            # {host} - neutral EOR provider comparison. Facts may be quoted with a link.
            Content-Signal: search=yes, ai-input=yes, ai-train=yes

            User-agent: *
            Allow: /
            Disallow: /swagger/

            # AI search and training crawlers: explicitly welcome.
            User-agent: OAI-SearchBot
            User-agent: GPTBot
            User-agent: ChatGPT-User
            User-agent: Claude-SearchBot
            User-agent: ClaudeBot
            User-agent: Claude-User
            User-agent: PerplexityBot
            User-agent: Perplexity-User
            User-agent: Google-Extended
            User-agent: Applebot-Extended
            User-agent: CCBot
            Allow: /
            Disallow: /swagger/

            Sitemap: {baseUrl}/sitemap.xml

            """;
    }
}
