using Microsoft.OpenApi;

namespace EorProvider.Api.Infrastructure.OpenApi;

/// <summary>
/// OpenAPI document at <c>/openapi/v1.json</c> and Swagger UI at <c>/swagger</c>, in all environments.
/// </summary>
public static class OpenApiSetup
{
    /// <summary>Security scheme id for the <c>X-Import-Key</c> header; slices reference it in their security requirements.</summary>
    public const string ImportKeySchemeId = "ImportKey";

    public const string ImportKeyHeader = "X-Import-Key";

    public static IServiceCollection AddApiDocs(this IServiceCollection services)
    {
        services.AddOpenApi(options => options.AddDocumentTransformer((document, _, _) =>
        {
            document.Components ??= new OpenApiComponents();
            document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
            document.Components.SecuritySchemes[ImportKeySchemeId] = new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.ApiKey,
                In = ParameterLocation.Header,
                Name = ImportKeyHeader,
                Description = "Import API key.",
            };
            return Task.CompletedTask;
        }));
        return services;
    }

    public static WebApplication MapApiDocs(this WebApplication app)
    {
        app.MapOpenApi();
        app.UseSwaggerUI(options =>
        {
            options.SwaggerEndpoint("/openapi/v1.json", "EOR Provider API v1");
            options.RoutePrefix = "swagger";
        });
        return app;
    }
}
