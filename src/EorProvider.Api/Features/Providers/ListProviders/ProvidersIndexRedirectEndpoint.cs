namespace EorProvider.Api.Features.Providers.ListProviders;

/// <summary>GET /providers: 301 to the listing at <c>/</c> (provider pages live under <c>/providers/{slug}</c>).</summary>
public static class ProvidersIndexRedirectEndpoint
{
    public static IEndpointRouteBuilder MapProvidersIndexRedirect(this IEndpointRouteBuilder app)
    {
        app.MapGet("/providers", () => TypedResults.LocalRedirect("/", permanent: true))
            .ExcludeFromDescription();
        return app;
    }
}
