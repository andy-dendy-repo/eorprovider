using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.OpenApi;

namespace EorProvider.Api.Infrastructure.OpenApi;

/// <summary>
/// Two OpenAPI documents. Public <c>v1</c> at <c>/openapi/v1.json</c> with Swagger UI at <c>/swagger</c>: every endpoint without a
/// group name. Admin (<see cref="AdminApi.GroupName"/>): the admin API and the import, with the <c>X-Import-Key</c> scheme;
/// served at <c>/api/admin/openapi.json</c> (needs the key) and, when <c>Admin:Path</c> is set, at
/// <c>/{Admin:Path}/swagger/admin.json</c> with Swagger UI at <c>/{Admin:Path}/swagger</c> (both need the admin login).
/// </summary>
public static class OpenApiSetup
{
    /// <summary>Public document name.</summary>
    public const string PublicDocument = "v1";

    /// <summary>Security scheme id for the <c>X-Import-Key</c> header (admin document only).</summary>
    public const string ImportKeySchemeId = "ImportKey";

    public const string ImportKeyHeader = ImportKeyFilter.Header;

    public static IServiceCollection AddApiDocs(this IServiceCollection services)
    {
        services.AddOpenApi(PublicDocument, options => options.ShouldInclude = description => description.GroupName is null);
        services.AddOpenApi(AdminApi.GroupName, options =>
        {
            options.ShouldInclude = description => description.GroupName == AdminApi.GroupName;
            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Info.Title = "EOR Provider admin API";
                document.Info.Description =
                    "Provider maintenance and the import. Every operation needs the X-Import-Key header (401 without it).";
                document.Components ??= new OpenApiComponents();
                document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
                document.Components.SecuritySchemes[ImportKeySchemeId] = new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.ApiKey,
                    In = ParameterLocation.Header,
                    Name = ImportKeyHeader,
                    Description = "Access key (config Import:ApiKey).",
                };
                return Task.CompletedTask;
            });
            options.AddOperationTransformer((operation, context, _) =>
            {
                operation.Security ??= [];
                operation.Security.Add(new OpenApiSecurityRequirement
                {
                    [new OpenApiSecuritySchemeReference(ImportKeySchemeId, context.Document)] = [],
                });
                return Task.CompletedTask;
            });
        });
        return services;
    }

    public static WebApplication MapApiDocs(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        // MapOpenApi needs a {documentName} parameter; the constraints pin each URL to its one document.
        app.MapOpenApi($"/openapi/{{documentName:regex(^{PublicDocument}$)}}.json");
        app.MapOpenApi($"/api/{{documentName:regex(^{AdminApi.GroupName}$)}}/openapi.json").RequireImportKey();
        app.UseSwaggerUI(options =>
        {
            options.SwaggerEndpoint($"/openapi/{PublicDocument}.json", "EOR Provider API v1");
            options.RoutePrefix = "swagger";
        });

        var admin = app.Services.GetRequiredService<AdminSettings>();
        if (admin.Enabled)
        {
            // No RequireAuthorization: the guard below runs first for every /{Admin:Path}/swagger* request and both challenges
            // anonymous users and sets the admin headers (UseAuthorization would challenge before the guard, without them).
            app.MapOpenApi($"/{admin.Path}/swagger/{{documentName:regex(^{AdminApi.GroupName}$)}}.json");
            app.UseWhen(context => IsAdminSwagger(context, admin), branch => branch.Use(GuardAdminSwaggerAsync));
            app.UseSwaggerUI(options =>
            {
                options.SwaggerEndpoint($"{admin.Root}/swagger/{AdminApi.GroupName}.json", "EOR Provider admin API");
                options.RoutePrefix = $"{admin.Path}/swagger";
                options.DocumentTitle = "Admin API";
            });
        }

        return app;
    }

    // Case-insensitive like routing; the cookie is only sent for the exact-case path, so other casings end at the login.
    private static bool IsAdminSwagger(HttpContext context, AdminSettings admin) =>
        context.Request.Path.StartsWithSegments(admin.Root + "/swagger", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Admin Swagger UI and document: admin headers (<c>no-store</c>, <c>noindex</c>, <c>no-referrer</c>) and the admin login.
    /// Anonymous requests are challenged, which redirects to the login page with a return URL.
    /// </summary>
    private static async Task GuardAdminSwaggerAsync(HttpContext context, RequestDelegate next)
    {
        // Set when the response starts, so the Swagger UI middleware's own Cache-Control cannot overwrite no-store.
        var response = context.Response;
        response.OnStarting(() =>
        {
            response.Headers.CacheControl = "no-store";
            response.Headers["X-Robots-Tag"] = "noindex, nofollow";
            response.Headers["Referrer-Policy"] = "no-referrer";
            return Task.CompletedTask;
        });
        if (context.User.Identity?.IsAuthenticated != true)
        {
            await context.ChallengeAsync(AdminSetup.Scheme);
            return;
        }

        await next(context);
    }
}
