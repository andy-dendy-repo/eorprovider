using Microsoft.AspNetCore.Http.Metadata;

namespace EorProvider.Api.Infrastructure.Web;

/// <summary>
/// The <c>X-Import-Key</c> guard of the import endpoint, the admin API (<c>/api/admin</c>) and the admin OpenAPI document.
/// Endpoints opt in with <see cref="RequireImportKey{TBuilder}"/>; <see cref="UseImportKey"/> checks them after routing and
/// <em>before</em> the endpoint runs, so no request body is read or bound for a caller without the key. No key configured
/// (<c>Import:ApiKey</c>): 404. Missing or wrong key: 401. Every guarded response is <c>Cache-Control: no-store</c>.
/// </summary>
public static class ImportKeyFilter
{
    /// <summary>Request header that carries the access key (<see cref="AccessKey"/>).</summary>
    public const string Header = "X-Import-Key";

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

            var provided = context.Request.Headers[Header].ToString();
            if (provided.Length == 0 || !AccessKey.Matches(expected, provided))
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return;
            }

            await next(context);
        });

    /// <summary>Endpoint metadata: the endpoint needs the access key.</summary>
    private sealed class RequiredMetadata
    {
        public static readonly RequiredMetadata Instance = new();
    }
}
