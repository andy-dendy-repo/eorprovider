using EorProvider.Api.Infrastructure.OpenApi;
using EorProvider.Api.Infrastructure.Web;

namespace EorProvider.Api.Features.Admin.ApiDocs;

/// <summary>
/// The admin OpenAPI document (admin API and import, with the <c>X-Import-Key</c> scheme), never at a public URL:
/// GET /api/admin/openapi.json needs <c>X-Import-Key</c> (for scripts and agents); GET /{Admin:Path}/openapi.json needs the
/// admin login cookie (for the admin Swagger UI page). Both are <c>no-store</c> and <c>noindex</c>.
/// </summary>
public static class AdminApiDocsEndpoint
{
    private const string JsonContentType = "application/json;charset=utf-8";

    public static IEndpointRouteBuilder MapAdminApiDocs(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        app.MapAdminApi()
            .MapGet("/openapi.json", DocumentAsync)
            .WithName("AdminOpenApiDocument")
            .ExcludeFromDescription();

        var admin = app.ServiceProvider.GetRequiredService<AdminSettings>();
        if (admin.Enabled)
        {
            app.MapGet(admin.Url("openapi.json"), async (HttpContext context, CancellationToken cancellationToken) =>
                {
                    context.Response.Headers.CacheControl = "no-store";
                    context.Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
                    return await DocumentAsync(context.RequestServices, cancellationToken);
                })
                .RequireAuthorization() // the admin cookie (default scheme); anonymous users are sent to the login page
                .ExcludeFromDescription();
        }

        return app;
    }

    private static async Task<IResult> DocumentAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        TypedResults.Text(await OpenApiSetup.AdminDocumentJsonAsync(services, cancellationToken), JsonContentType);
}
