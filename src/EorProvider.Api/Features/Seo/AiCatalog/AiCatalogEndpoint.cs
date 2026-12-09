using System.Text.Encodings.Web;
using System.Text.Json;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.Net.Http.Headers;

namespace EorProvider.Api.Features.Seo.AiCatalog;

/// <summary>
/// GET /.well-known/ai-catalog.json: the AI catalog that points agents to the MCP server card (<c>/mcp/server-card</c>).
/// Public, CORS-open, cached.
/// </summary>
public static class AiCatalogEndpoint
{
    public const string Path = "/.well-known/ai-catalog.json";
    public const string ContentType = "application/ai-catalog+json";
    public const string ServerCardType = "application/mcp-server-card+json";

    // Relaxed escaping keeps "+" in media types readable; safe because the body is served as JSON, never inside HTML.
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static IEndpointRouteBuilder MapAiCatalog(this IEndpointRouteBuilder app)
    {
        app.MapGet(Path, (HttpResponse response, SiteSettings site) =>
            {
                response.Headers.AccessControlAllowOrigin = "*";
                response.Headers[HeaderNames.CacheControl] = "public, max-age=3600";
                return TypedResults.Json(Build(site), Options, ContentType);
            })
            .CacheOutput(SiteCache.PagesPolicy)
            .ExcludeFromDescription();
        return app;
    }

    /// <summary>The catalog with one entry, e.g. <c>urn:air:eorprovider.com:mcp:directory</c> → the server card URL.</summary>
    public static AiCatalogDocument Build(SiteSettings site)
    {
        ArgumentNullException.ThrowIfNull(site);
        var host = new Uri(site.BaseUrl).Host;
        return new AiCatalogDocument(
            "1.0",
            [new AiCatalogEntry($"urn:air:{host}:mcp:directory", ServerCardType, site.Absolute(McpSetup.Path + "/server-card"))]);
    }
}

public sealed record AiCatalogDocument(string SpecVersion, IReadOnlyList<AiCatalogEntry> Entries);

/// <param name="Type">Media type of the document at <paramref name="Url"/>.</param>
public sealed record AiCatalogEntry(string Identifier, string Type, string Url);
