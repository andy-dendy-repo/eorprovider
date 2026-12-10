using Microsoft.AspNetCore.Http.Features;
using ModelContextProtocol.Protocol;

namespace EorProvider.Api.Infrastructure.Web;

/// <summary>
/// The public, read-only MCP server at <see cref="Path"/> (Streamable HTTP, stateless, no auth). Tools are the
/// <c>[McpServerToolType]</c> classes in the slices (<c>XxxTool.cs</c>), found by assembly scan. Rate limited like the JSON API
/// (<see cref="SiteRateLimits.PublicApiPolicy"/>), never output-cached, left out of the OpenAPI document.
/// </summary>
public static class McpSetup
{
    public const string Path = "/mcp";

    /// <summary>Reverse-DNS server name, as in the MCP registry and the server card.</summary>
    public const string ServerName = "com.eorprovider/directory";

    public const string Title = SiteSettings.SiteName;

    public const string Version = "1.0.0";

    public const string Description =
        "Neutral comparison data on Employer of Record (EOR) providers: published prices, country coverage, entity model, terms and sources.";

    /// <summary>
    /// Protocol revisions supported by ModelContextProtocol.AspNetCore 2.4.1, newest first (the SDK keeps its list internal).
    /// Update together with the package.
    /// </summary>
    public static IReadOnlyList<string> ProtocolVersions { get; } =
        ["2026-07-28", "2025-11-25", "2025-06-18", "2025-03-26", "2024-11-05"];

    /// <summary>Instructions sent to clients on connect: what the data is, how to search, how to cite.</summary>
    public const string Instructions =
        "EOR Provider is a neutral comparison of Employer of Record (EOR) providers, built from each vendor's own published pages "
        + "and from public EOR directories. No provider pays for placement or ranking; the EOR Provider editors set the list order. "
        + "A missing (null) value means the provider does not publish it; it is never estimated, so say 'not published' rather than guessing. "
        + "Start with search_eor_providers (filter by country, services, entity model, price). "
        + "Use list_eor_countries for valid ISO country codes. Use get_eor_provider with a slug from the search results for prices "
        + "per country, terms, ratings and source URLs. Prices are in US dollars per employee per month unless stated otherwise. "
        + "Always cite the provider's pageUrl when you use a figure.";

    public static IServiceCollection AddSiteMcp(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var site = new SiteSettings(configuration["Site:BaseUrl"]);

        services.AddMcpServer(options =>
            {
                options.ServerInfo = new Implementation
                {
                    Name = ServerName,
                    Title = Title,
                    Version = Version,
                    Description = Description,
                    WebsiteUrl = site.Absolute("/developers"),
                };
                options.ServerInstructions = Instructions;
            })
            // Stateless: no sessions and no GET/DELETE on /mcp, which is what lets McpBrowserRedirectEndpoint map GET /mcp.
            // Switching to stateful would make that route ambiguous.
            .WithHttpTransport(options => options.Stateless = true)
            .WithToolsFromAssembly(typeof(McpSetup).Assembly);
        return services;
    }

    /// <summary>Largest accepted POST body on <see cref="Path"/>; bigger requests get 413.</summary>
    public const int MaxRequestBytes = 64 * 1024;

    /// <summary>
    /// Caps request bodies on <see cref="Path"/> at <see cref="MaxRequestBytes"/> (real JSON-RPC requests are well under 1 KB;
    /// Kestrel's default is 30 MB). MapMcp endpoints are plain request delegates, so request-size metadata would not apply.
    /// </summary>
    public static IApplicationBuilder UseMcpRequestSizeLimit(this IApplicationBuilder app) =>
        app.Use((context, next) =>
        {
            if (!context.Request.Path.StartsWithSegments(Path, StringComparison.OrdinalIgnoreCase))
            {
                return next(context);
            }

            if (context.Request.ContentLength > MaxRequestBytes)
            {
                context.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
                return Task.CompletedTask;
            }

            // Chunked bodies: Kestrel stops reading past the limit and answers 413.
            if (context.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit)
            {
                limit.MaxRequestBodySize = MaxRequestBytes;
            }

            return next(context);
        });

    public static IEndpointRouteBuilder MapSiteMcp(this IEndpointRouteBuilder app)
    {
        app.MapMcp(Path)
            .RequireRateLimiting(SiteRateLimits.PublicApiPolicy)
            .ExcludeFromDescription();
        return app;
    }
}
