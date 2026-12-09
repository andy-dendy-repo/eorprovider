using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.OpenApi;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;

namespace EorProvider.Api.Features.Import.UpsertSourceItem;

/// <summary>
/// PUT /api/import/items: upsert one imported source item and its provider payload.
/// Needs header <c>X-Import-Key</c> equal to config <c>Import:ApiKey</c>; without a configured key the endpoint is 404.
/// </summary>
public static class UpsertSourceItemEndpoint
{
    private const string KeyHeader = OpenApiSetup.ImportKeyHeader;
    private const string KeySetting = "Import:ApiKey";

    public static IEndpointRouteBuilder MapUpsertSourceItem(this IEndpointRouteBuilder app)
    {
        app.MapPut("/api/import/items", HandleAsync)
            .AddEndpointFilter(RequireImportKeyAsync)
            .WithName("UpsertSourceItem")
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status404NotFound)
            .AddOpenApiOperationTransformer(async (operation, context, cancellationToken) =>
            {
                // Docs only. Not .Accepts<T>(): that makes routing answer 415 before the key filter runs.
                operation.RequestBody = new OpenApiRequestBody
                {
                    Required = true,
                    Content = new Dictionary<string, OpenApiMediaType>
                    {
                        ["application/json"] = new()
                        {
                            Schema = await context.GetOrCreateSchemaAsync(typeof(UpsertSourceItemRequest), cancellationToken: cancellationToken),
                        },
                    },
                };
                operation.Security ??= [];
                operation.Security.Add(new OpenApiSecurityRequirement
                {
                    [new OpenApiSecuritySchemeReference(OpenApiSetup.ImportKeySchemeId, context.Document)] = [],
                });
            });
        return app;
    }

    // The body is read here, not bound by the framework, so the key filter runs before any parsing.
    private static async Task<Results<Ok<UpsertSourceItemResponse>, ValidationProblem>> HandleAsync(
        HttpRequest httpRequest,
        AppDbContext db,
        [FromServices] IOutputCacheStore outputCache,
        CancellationToken cancellationToken)
    {
        if (!httpRequest.HasJsonContentType())
        {
            return Invalid("body", "Send application/json.");
        }

        UpsertSourceItemRequest? body;
        try
        {
            body = await httpRequest.ReadFromJsonAsync<UpsertSourceItemRequest>(cancellationToken);
        }
        catch (JsonException exception)
        {
            return Invalid(exception.Path is { Length: > 2 } path ? path[2..] : "body", "Invalid JSON for this field.");
        }

        var countryRows = await db.Countries.AsNoTracking()
            .Select(c => new { c.Code, c.Alpha3, c.Name })
            .ToListAsync(cancellationToken);
        var countries = new CountryResolver(countryRows.Select(c => (c.Code, c.Alpha3, c.Name)));

        var (request, errors) = UpsertSourceItemValidator.Validate(body, countries);
        if (request is null)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var response = await UpsertSourceItemHandler.HandleAsync(db, request, DateTimeOffset.UtcNow, cancellationToken);
        if (response.Status != UpsertStatus.Unchanged)
        {
            await outputCache.EvictByTagAsync(SiteCache.ProvidersTag, cancellationToken); // pages and SEO files show the new data
        }

        return TypedResults.Ok(response);
    }

    private static async ValueTask<object?> RequireImportKeyAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var configuration = context.HttpContext.RequestServices.GetRequiredService<IConfiguration>();
        var expected = configuration[KeySetting];
        if (string.IsNullOrEmpty(expected))
        {
            return TypedResults.NotFound(); // closed until a key is configured
        }

        var provided = context.HttpContext.Request.Headers[KeyHeader].ToString();
        if (provided.Length == 0 || !KeysMatch(expected, provided))
        {
            return TypedResults.Unauthorized();
        }

        return await next(context);
    }

    /// <summary>Constant-time comparison. Hashing first gives equal-length inputs, so the key length does not leak.</summary>
    private static bool KeysMatch(string expected, string provided) =>
        CryptographicOperations.FixedTimeEquals(
            SHA256.HashData(Encoding.UTF8.GetBytes(expected)),
            SHA256.HashData(Encoding.UTF8.GetBytes(provided)));

    private static ValidationProblem Invalid(string field, string message) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [field] = [message] });
}
