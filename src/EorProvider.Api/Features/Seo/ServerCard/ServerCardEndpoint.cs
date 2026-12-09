using System.Text.Json;
using System.Text.Json.Serialization;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.Net.Http.Headers;

namespace EorProvider.Api.Features.Seo.ServerCard;

/// <summary>
/// GET /mcp/server-card: the MCP server card (name, version, remote URL and protocol versions of <see cref="McpSetup"/>) for
/// clients and registries that discover servers before connecting. Public, CORS-open, cached.
/// </summary>
public static class ServerCardEndpoint
{
    public const string Path = McpSetup.Path + "/server-card";
    public const string ContentType = "application/mcp-server-card+json";
    public const string SchemaUrl = "https://static.modelcontextprotocol.io/schemas/v1/server-card.schema.json";

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static IEndpointRouteBuilder MapServerCard(this IEndpointRouteBuilder app)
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

    public static ServerCardDocument Build(SiteSettings site)
    {
        ArgumentNullException.ThrowIfNull(site);
        return new ServerCardDocument(
            SchemaUrl,
            McpSetup.ServerName,
            McpSetup.Title,
            McpSetup.Description,
            McpSetup.Version,
            site.Absolute("/developers"),
            [new ServerCardRemote("streamable-http", site.Absolute(McpSetup.Path), McpSetup.ProtocolVersions)]);
    }
}

/// <summary>Server card body; serialized camelCase.</summary>
public sealed record ServerCardDocument(
    [property: JsonPropertyName("$schema")] string Schema,
    string Name,
    string Title,
    string Description,
    string Version,
    string WebsiteUrl,
    IReadOnlyList<ServerCardRemote> Remotes);

/// <param name="Type">Transport, <c>streamable-http</c>.</param>
public sealed record ServerCardRemote(string Type, string Url, IReadOnlyList<string> SupportedProtocolVersions);
