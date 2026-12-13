using Microsoft.AspNetCore.Http.Metadata;

namespace EorProvider.Api.Infrastructure.Web;

/// <summary>
/// The access-key guard of the import endpoint, the admin API (<c>/api/admin</c>), the admin MCP server
/// (<see cref="McpSetup.AdminPath"/>) and the admin OpenAPI document. The key comes in <c>X-Import-Key: &lt;key&gt;</c> or
/// <c>Authorization: Bearer &lt;key&gt;</c> (scheme case-insensitive; the form remote MCP clients such as Claude connectors send).
/// Endpoints opt in with <see cref="RequireImportKey{TBuilder}"/>; <see cref="UseImportKey"/> checks them after routing and
/// <em>before</em> the endpoint runs, so no request body is read or bound for a caller without the key. No key configured
/// (<c>Import:ApiKey</c>): 404. Missing or wrong key: 401. Every guarded response is <c>Cache-Control: no-store</c>.
/// </summary>
public static class ImportKeyFilter
{
    /// <summary>Request header that carries the access key (<see cref="AccessKey"/>).</summary>
    public const string Header = "X-Import-Key";

    /// <summary>Authentication scheme of the alternative <c>Authorization: Bearer &lt;key&gt;</c> header.</summary>
    public const string BearerScheme = "Bearer";

    /// <summary>Marks the endpoint(s) as guarded by the access key and documents the 401/404 answers.</summary>
    public static TBuilder RequireImportKey<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Add(endpoint =>
        {
            endpoint.Metadata.Add(RequiredMetadata.Instance);
            endpoint.Metadata.Add(new ProducesResponseTypeMetadata(StatusCodes.Status401Unauthorized, typeof(void)));
            endpoint.Metadata.Add(new ProducesResponseTypeMetadata(StatusCodes.Status404NotFound, typeof(void)));
        });
        return builder;
    }

    /// <summary>The key check for endpoints marked with <see cref="RequireImportKey{TBuilder}"/>. Call after <c>UseRouting</c>.</summary>
    public static IApplicationBuilder UseImportKey(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            if (context.GetEndpoint()?.Metadata.GetMetadata<RequiredMetadata>() is null)
            {
                await next(context);
                return;
            }

            context.Response.Headers.CacheControl = "no-store";
            var expected = AccessKey.Configured(context.RequestServices.GetRequiredService<IConfiguration>());
            if (expected is null)
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound; // closed until a key is configured
                return;
            }

            var provided = ProvidedKey(context.Request);
            if (provided.Length == 0 || !AccessKey.Matches(expected, provided))
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return;
            }

            await next(context);
        });

    /// <summary>
    /// The key the caller sent: <see cref="Header"/> when present, else the token of <c>Authorization: Bearer &lt;key&gt;</c>;
    /// empty when neither is set.
    /// </summary>
    public static string ProvidedKey(HttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var header = request.Headers[Header].ToString();
        if (header.Length > 0)
        {
            return header;
        }

        var authorization = request.Headers.Authorization.ToString().Trim();
        return authorization.Length > BearerScheme.Length
            && authorization.StartsWith(BearerScheme, StringComparison.OrdinalIgnoreCase)
            && char.IsWhiteSpace(authorization[BearerScheme.Length])
                ? authorization[(BearerScheme.Length + 1)..].Trim()
                : string.Empty;
    }

    /// <summary>Endpoint metadata: the endpoint needs the access key.</summary>
    private sealed class RequiredMetadata
    {
        public static readonly RequiredMetadata Instance = new();
    }
}
