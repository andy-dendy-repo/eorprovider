using System.Text.Json;
using EorProvider.Api.Infrastructure.OpenApi;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.OpenApi;

namespace EorProvider.Api.Infrastructure.Web;

/// <summary>
/// Shared plumbing of the key-protected endpoints (the admin API under <c>/api/admin</c> and the import): header
/// <c>X-Import-Key</c> must equal the access key (<see cref="AccessKey"/>; 404 while none is configured, 401 when missing or
/// wrong), responses carry <c>Cache-Control: no-store</c> and <c>X-Robots-Tag: noindex, nofollow</c>, and the endpoints are
/// described in the <c>admin</c> OpenAPI document only (never in the public <c>v1</c>). None of them is output-cached (they
/// have no <c>CacheOutput</c> policy).
/// </summary>
public static class AdminApi
{
    /// <summary>Route prefix of the admin API.</summary>
    public const string Prefix = "/api/admin";

    /// <summary>
    /// A route group at <see cref="Prefix"/> with <see cref="RequireAccessKey{TBuilder}"/> applied. Endpoints that read a JSON
    /// body take <see cref="HttpRequest"/> and call <see cref="ReadJsonAsync{T}"/>, so the key check runs before any parsing.
    /// </summary>
    public static RouteGroupBuilder MapAdminApi(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        return app.MapGroup(Prefix).RequireAccessKey();
    }

    /// <summary>Key filter, no-store/noindex headers, <c>admin</c> OpenAPI document with the key security requirement.</summary>
    public static TBuilder RequireAccessKey<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.AddEndpointFilter(RequireKeyAsync);
        builder.WithGroupName(OpenApiSetup.AdminDocument);
        builder.AddOpenApiOperationTransformer((operation, context, _) =>
        {
            operation.Security ??= [];
            operation.Security.Add(new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference(OpenApiSetup.ImportKeySchemeId, context.Document)] = [],
            });
            operation.Responses ??= [];
            operation.Responses.TryAdd("401", new OpenApiResponse { Description = "Missing or wrong X-Import-Key." });
            operation.Responses.TryAdd("404", new OpenApiResponse { Description = "Not found (or no access key configured)." });
            return Task.CompletedTask;
        });
        return builder;
    }

    /// <summary>
    /// Documents a JSON request body of type <typeparamref name="T"/> without binding it (not <c>Accepts&lt;T&gt;</c>, which
    /// makes routing answer 415 before the key filter runs).
    /// </summary>
    public static RouteHandlerBuilder WithJsonBody<T>(this RouteHandlerBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder
            .ProducesValidationProblem()
            .AddOpenApiOperationTransformer(async (operation, context, cancellationToken) =>
            {
                operation.RequestBody = new OpenApiRequestBody
                {
                    Required = true,
                    Content = new Dictionary<string, OpenApiMediaType>
                    {
                        ["application/json"] = new()
                        {
                            Schema = await context.GetOrCreateSchemaAsync(typeof(T), cancellationToken: cancellationToken),
                        },
                    },
                };
            });
    }

    /// <summary>Reads a JSON body (web defaults: camelCase, case-insensitive). Errors come back as a validation problem.</summary>
    public static async Task<(T? Body, ValidationProblem? Problem)> ReadJsonAsync<T>(HttpRequest request, CancellationToken cancellationToken)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!request.HasJsonContentType())
        {
            return (null, Invalid("body", "Send application/json."));
        }

        try
        {
            var body = await request.ReadFromJsonAsync<T>(cancellationToken);
            return body is null ? (null, Invalid("body", "A JSON body is required.")) : (body, null);
        }
        catch (JsonException exception)
        {
            return (null, Invalid(exception.Path is { Length: > 2 } path ? path[2..] : "body", "Invalid JSON for this field."));
        }
    }

    /// <summary>A 400 validation problem with one error.</summary>
    public static ValidationProblem Invalid(string field, string message) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [field] = [message] });

    private static async ValueTask<object?> RequireKeyAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        http.Response.Headers.CacheControl = "no-store";
        http.Response.Headers["X-Robots-Tag"] = "noindex, nofollow";

        var expected = AccessKey.Configured(http.RequestServices.GetRequiredService<IConfiguration>());
        if (expected is null)
        {
            return TypedResults.NotFound(); // closed until a key is configured
        }

        var provided = http.Request.Headers[OpenApiSetup.ImportKeyHeader].ToString();
        if (provided.Length == 0 || !AccessKey.Matches(expected, provided))
        {
            return TypedResults.Unauthorized();
        }

        return await next(context);
    }
}
