using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace EorProvider.Api.Infrastructure.OpenApi;

/// <summary>
/// Two OpenAPI documents. <see cref="PublicDocument"/> (<c>/openapi/v1.json</c>, Swagger UI at <c>/swagger</c>, all
/// environments) describes only the public API. <see cref="AdminDocument"/> describes the key-protected endpoints (admin API
/// and import, put there by <c>AdminApi.RequireAccessKey</c>) with the <c>X-Import-Key</c> security scheme; it is never mapped
/// publicly and is served only by the admin slice (<c>GET /api/admin/openapi.json</c> with the key, or behind the admin login).
/// </summary>
public static class OpenApiSetup
{
    /// <summary>Name of the public document.</summary>
    public const string PublicDocument = "v1";

    /// <summary>Name of the admin document (also the endpoints' group name).</summary>
    public const string AdminDocument = "admin";

    /// <summary>Security scheme id for the <c>X-Import-Key</c> header (admin document only).</summary>
    public const string ImportKeySchemeId = "ImportKey";

    public const string ImportKeyHeader = "X-Import-Key";

    public static IServiceCollection AddApiDocs(this IServiceCollection services)
    {
        services.AddOpenApi(PublicDocument, options => options.ShouldInclude = description => description.GroupName is null);
        services.AddOpenApi(AdminDocument, options =>
        {
            options.ShouldInclude = description => description.GroupName == AdminDocument;
            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Info.Title = "EOR Provider admin API";
                document.Info.Description =
                    $"Read and change providers, their facts and visibility. Every request needs header {ImportKeyHeader}.";
                document.Components ??= new OpenApiComponents();
                document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
                document.Components.SecuritySchemes[ImportKeySchemeId] = new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.ApiKey,
                    In = ParameterLocation.Header,
                    Name = ImportKeyHeader,
                    Description = "The access key (config Import:ApiKey).",
                };
                return Task.CompletedTask;
            });
        });
        return services;
    }

    public static WebApplication MapApiDocs(this WebApplication app)
    {
        // Only the public document has a public URL; the admin document is served by the admin slice behind the key or login.
        app.MapOpenApi($"/openapi/{PublicDocument}.json");
        app.UseSwaggerUI(options =>
        {
            options.SwaggerEndpoint($"/openapi/{PublicDocument}.json", "EOR Provider API v1");
            options.RoutePrefix = "swagger";
        });
        return app;
    }

    /// <summary>The admin document as OpenAPI 3.1 JSON.</summary>
    public static async Task<string> AdminDocumentJsonAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(services);
        var provider = services.GetRequiredKeyedService<IOpenApiDocumentProvider>(AdminDocument);
        var document = await provider.GetOpenApiDocumentAsync(cancellationToken);
        return await document.SerializeAsJsonAsync(OpenApiSpecVersion.OpenApi3_1, cancellationToken);
    }
}
