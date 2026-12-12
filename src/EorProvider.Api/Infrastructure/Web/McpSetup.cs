using System.Reflection;
using Microsoft.AspNetCore.Http.Features;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace EorProvider.Api.Infrastructure.Web;

/// <summary>
/// Two MCP servers (Streamable HTTP, stateless) on one SDK registration. The public, read-only server at <see cref="Path"/> (no
/// auth, rate limited like the JSON API by <see cref="SiteRateLimits.PublicApiPolicy"/>) and the admin server at
/// <see cref="AdminPath"/> (access key via <see cref="ImportKeyFilter"/>, not rate limited, listed nowhere public). Tools are the
/// <c>[McpServerToolType]</c> classes in the slices (<c>XxxTool.cs</c>), split by namespace into <see cref="McpToolSets"/>: types
/// under <see cref="AdminToolsNamespace"/> are admin tools, the rest public. Neither endpoint is output-cached or in the
/// OpenAPI documents.
/// </summary>
public static class McpSetup
{
    public const string Path = "/mcp";

    /// <summary>The admin MCP server: the admin API's actions as tools, guarded by the access key.</summary>
    public const string AdminPath = "/api/admin/mcp";

    /// <summary>Tool types in this namespace (or below) are served only on <see cref="AdminPath"/>.</summary>
    public const string AdminToolsNamespace = "EorProvider.Api.Features.Admin";

    /// <summary>Server name of the admin MCP server (not in any registry).</summary>
    public const string AdminServerName = "com.eorprovider/admin";

    public const string AdminTitle = SiteSettings.SiteName + " admin";

    public const string AdminDescription =
        "Admin tools of EOR Provider: create, research and update provider data (core fields, services, prices, countries, terms, ratings, aliases).";

    /// <summary>Instructions sent to clients of the admin server on connect: the write flow and the sourcing rules.</summary>
    public const string AdminInstructions =
        "Admin tools for the EOR Provider directory; every write is live on the public site at once. "
        + "Flow: admin_list_providers to find the provider id, then the admin_get_* / admin_list_* tools to read what is stored, "
        + "then write one resource at a time (core fields, services, one price, one country, one term, one rating, one alias). "
        + "admin_update_provider replaces every core field (a field left out becomes null, including description): read with "
        + "admin_get_provider first and send the whole record back with your changes. "
        + "Only store facts the provider publishes; give every price, country, term and rating the sourceUrl of the page that "
        + "states it and verifiedOn (yyyy-MM-dd) of the day you checked. Never estimate a missing value. "
        + "Prefer admin_set_provider_visibility (hide) over admin_delete_provider; delete only when asked.";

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
            // Switching to stateful would make that route ambiguous. It is also what makes the tool split safe: the SDK builds a
            // fresh McpServerOptions (IOptionsFactory.Create) for every request and then calls ConfigureSessionOptions on it.
            .WithHttpTransport(options =>
            {
                options.Stateless = true;
                options.ConfigureSessionOptions = ConfigureServerAsync;
            });
        // No WithToolsFromAssembly: tools registered in DI would be added to every request's options, i.e. to both servers.
        services.AddSingleton(provider => McpToolSets.Create(typeof(McpSetup).Assembly, provider));
        return services;
    }

    /// <summary>
    /// Per request (stateless): the admin tool set, server info and instructions only on the endpoint mapped by
    /// <see cref="MapSiteMcp"/> at <see cref="AdminPath"/> (which carries the access-key guard); the public set everywhere else
    /// (fail closed). <paramref name="options"/> is the request's own instance, so assigning to it changes no other request.
    /// </summary>
    private static Task ConfigureServerAsync(HttpContext context, McpServerOptions options, CancellationToken cancellationToken)
    {
        var tools = context.RequestServices.GetRequiredService<McpToolSets>();
        if (!IsAdminEndpoint(context))
        {
            options.ToolCollection = tools.Public;
            return Task.CompletedTask;
        }

        options.ToolCollection = tools.Admin;
        options.ServerInstructions = AdminInstructions;
        options.ServerInfo = new Implementation
        {
            Name = AdminServerName,
            Title = AdminTitle,
            Version = Version,
            Description = AdminDescription,
        };
        return Task.CompletedTask;
    }

    /// <summary>True only for the admin MCP endpoint (marked with <see cref="AdminEndpointMetadata"/> by <see cref="MapSiteMcp"/>).</summary>
    public static bool IsAdminEndpoint(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return context.GetEndpoint()?.Metadata.GetMetadata<AdminEndpointMetadata>() is not null;
    }

    /// <summary>Largest accepted POST body on <see cref="Path"/> and <see cref="AdminPath"/>; bigger requests get 413.</summary>
    public const int MaxRequestBytes = 64 * 1024;

    /// <summary>
    /// Caps request bodies on <see cref="Path"/> and <see cref="AdminPath"/> at <see cref="MaxRequestBytes"/> (public JSON-RPC
    /// requests are well under 1 KB, an admin write with a full description a few KB; Kestrel's default is 30 MB). MapMcp
    /// endpoints are plain request delegates, so request-size metadata would not apply.
    /// </summary>
    public static IApplicationBuilder UseMcpRequestSizeLimit(this IApplicationBuilder app) =>
        app.Use((context, next) =>
        {
            if (!context.Request.Path.StartsWithSegments(Path, StringComparison.OrdinalIgnoreCase)
                && !context.Request.Path.StartsWithSegments(AdminPath, StringComparison.OrdinalIgnoreCase))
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
        app.MapMcp(AdminPath)
            .WithMetadata(AdminEndpointMetadata.Instance)
            .RequireImportKey()
            .ExcludeFromDescription();
        return app;
    }

    /// <summary>Endpoint metadata of the admin MCP endpoint (selects the admin tool set).</summary>
    private sealed class AdminEndpointMetadata
    {
        public static readonly AdminEndpointMetadata Instance = new();
    }
}

/// <summary>
/// The MCP tools of the app, built once from the <c>[McpServerToolType]</c> classes: <see cref="Admin"/> (types under
/// <see cref="McpSetup.AdminToolsNamespace"/>) and <see cref="Public"/> (all others). Both collections are only read after
/// <see cref="Create"/>; requests get them assigned, never copied into or added to.
/// </summary>
public sealed class McpToolSets
{
    private McpToolSets(McpServerPrimitiveCollection<McpServerTool> publicTools, McpServerPrimitiveCollection<McpServerTool> adminTools)
    {
        Public = publicTools;
        Admin = adminTools;
    }

    /// <summary>Tools of the public server at <see cref="McpSetup.Path"/>.</summary>
    public McpServerPrimitiveCollection<McpServerTool> Public { get; }

    /// <summary>Tools of the admin server at <see cref="McpSetup.AdminPath"/>.</summary>
    public McpServerPrimitiveCollection<McpServerTool> Admin { get; }

    /// <summary>True for a tool type that belongs to the admin server.</summary>
    public static bool IsAdminToolType(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return type.Namespace is { } ns
            && (ns == McpSetup.AdminToolsNamespace || ns.StartsWith(McpSetup.AdminToolsNamespace + ".", StringComparison.Ordinal));
    }

    /// <summary>
    /// Scans <paramref name="assembly"/> like the SDK's <c>WithToolsFromAssembly</c> (static <c>[McpServerTool]</c> methods of
    /// <c>[McpServerToolType]</c> classes), with <paramref name="services"/> to tell injected services from tool arguments.
    /// </summary>
    public static McpToolSets Create(Assembly assembly, IServiceProvider services)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        ArgumentNullException.ThrowIfNull(services);
        var publicTools = new McpServerPrimitiveCollection<McpServerTool>();
        var adminTools = new McpServerPrimitiveCollection<McpServerTool>();
        foreach (var type in assembly.GetTypes().Where(t => t.GetCustomAttribute<McpServerToolTypeAttribute>() is not null))
        {
            var target = IsAdminToolType(type) ? adminTools : publicTools;
            foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance)
                .Where(m => m.GetCustomAttribute<McpServerToolAttribute>() is not null))
            {
                if (!method.IsStatic)
                {
                    throw new InvalidOperationException($"MCP tool {type.FullName}.{method.Name} must be static.");
                }

                var tool = McpServerTool.Create(method, options: new McpServerToolCreateOptions { Services = services });
                if (!target.TryAdd(tool))
                {
                    throw new InvalidOperationException($"Duplicate MCP tool name '{tool.ProtocolTool.Name}'.");
                }
            }
        }

        return new McpToolSets(publicTools, adminTools);
    }
}
