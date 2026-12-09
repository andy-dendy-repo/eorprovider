using EorProvider.Api.Infrastructure.Web;
using Microsoft.Net.Http.Headers;

namespace EorProvider.Api.Features.Site.Developers;

/// <summary>
/// GET /mcp: the MCP endpoint only takes POST (stateless Streamable HTTP). A browser (Accept: text/html) is sent to the
/// developers page with a 302; anything else gets 405 with <c>Allow: POST</c>.
/// </summary>
public static class McpBrowserRedirectEndpoint
{
    public static IEndpointRouteBuilder MapMcpBrowserRedirect(this IEndpointRouteBuilder app)
    {
        app.MapGet(McpSetup.Path, (HttpRequest request, HttpResponse response) =>
            {
                if (AcceptsHtml(request))
                {
                    return Results.Redirect(DevelopersPageModel.Path);
                }

                // A body keeps UseSiteStatusCodePages from re-executing the empty 405 as the HTML not-found page.
                response.Headers.Allow = HttpMethods.Post;
                return Results.Text(
                    $"This MCP endpoint (Streamable HTTP) accepts POST only. How to connect: {DevelopersPageModel.Path}\n",
                    "text/plain",
                    statusCode: StatusCodes.Status405MethodNotAllowed);
            })
            .ExcludeFromDescription();
        return app;
    }

    private static bool AcceptsHtml(HttpRequest request) =>
        request.Headers[HeaderNames.Accept].Any(value => value is not null && value.Contains("text/html", StringComparison.OrdinalIgnoreCase));
}
