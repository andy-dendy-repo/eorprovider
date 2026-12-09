using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Net.Http.Headers;

namespace EorProvider.Api.Infrastructure.Web;

/// <summary>Razor Pages (pages live in the slices under <c>Features/</c>), output cache and static files for the public site.</summary>
public static class WebSetup
{
    private const string ImmutableCacheControl = "public,max-age=31536000,immutable";

    public static IServiceCollection AddSiteWeb(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton(new SiteSettings(configuration["Site:BaseUrl"]));
        services.AddSingleton(new AnalyticsSettings(configuration["Analytics:GaMeasurementId"]));
        services.TryAddSingleton(TimeProvider.System);
        services.AddRazorPages(options => options.RootDirectory = "/Features");
        services.AddOutputCache(options => options.AddPolicy(SiteCache.PagesPolicy, policy => policy
            .Expire(TimeSpan.FromMinutes(10))
            .SetVaryByQuery("*")
            .Tag(SiteCache.ProvidersTag)));
        return services;
    }

    /// <summary>Static files; vendored libraries (<c>/lib/</c>) and versioned URLs (<c>?v=</c>) are cached for a year.</summary>
    public static IApplicationBuilder UseSiteStaticFiles(this IApplicationBuilder app) =>
        app.UseStaticFiles(new StaticFileOptions
        {
            OnPrepareResponse = context =>
            {
                var request = context.Context.Request;
                if (request.Path.StartsWithSegments("/lib", StringComparison.OrdinalIgnoreCase) || request.Query.ContainsKey("v"))
                {
                    context.Context.Response.Headers[HeaderNames.CacheControl] = ImmutableCacheControl;
                }
            },
        });

    /// <summary>Empty error responses outside <c>/api</c> render the friendly <c>/not-found</c> page (API errors stay as they are).</summary>
    public static IApplicationBuilder UseSiteStatusCodePages(this IApplicationBuilder app) =>
        app.UseWhen(
            context => !context.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase),
            branch => branch.UseStatusCodePagesWithReExecute("/not-found"));
}
