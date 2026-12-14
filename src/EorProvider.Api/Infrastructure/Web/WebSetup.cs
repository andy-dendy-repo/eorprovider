using Microsoft.AspNetCore.OutputCaching;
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
        services.AddSingleton(new DatasetLinks(configuration["Dataset:GitHubUrl"], configuration["Dataset:HuggingFaceUrl"]));
        services.TryAddSingleton(TimeProvider.System);
        services.AddRazorPages(options => options.RootDirectory = "/Features");
        services.AddOutputCache(options => options.AddPolicy(SiteCache.PagesPolicy, policy => policy
            .Expire(TimeSpan.FromMinutes(10))
            .SetVaryByQuery("*")
            .Tag(SiteCache.ProvidersTag)));
        return services;
    }

    /// <summary>
    /// <c>Finally</c> convention for <c>MapRazorPages()</c>: removes output cache policies from pages marked
    /// <see cref="NeverOutputCacheAttribute"/> (every admin page, the contact form), so the site-wide
    /// <c>CacheOutput(SiteCache.PagesPolicy)</c> never applies to them (with no policy, nothing is cached).
    /// </summary>
    public static void NeverCacheMarkedPages(EndpointBuilder endpoint)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        if (!endpoint.Metadata.OfType<NeverOutputCacheAttribute>().Any())
        {
            return;
        }

        for (var i = endpoint.Metadata.Count - 1; i >= 0; i--)
        {
            if (endpoint.Metadata[i] is IOutputCachePolicy or OutputCacheAttribute)
            {
                endpoint.Metadata.RemoveAt(i);
            }
        }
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

    /// <summary>
    /// Empty error responses to GET/HEAD outside <c>/api</c> render the friendly <c>/not-found</c> page (API errors stay as they
    /// are). Other methods (admin form POSTs) keep their empty error response: a re-executed POST would hit the antiforgery check
    /// of the not-found page and turn e.g. a 429 into a 400. Admin URLs are left out too: the not-found page uses the public
    /// layout with analytics, which would send the secret admin path to Google.
    /// </summary>
    public static IApplicationBuilder UseSiteStatusCodePages(this IApplicationBuilder app) =>
        app.UseWhen(
            context => (HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method))
                && !context.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase)
                && !IsAdminPath(context),
            branch => branch.UseStatusCodePagesWithReExecute("/not-found"));

    // Case-insensitive like routing, so /ADMIN-PATH/x is excluded as well.
    private static bool IsAdminPath(HttpContext context) =>
        context.RequestServices.GetService<AdminSettings>() is { Enabled: true } admin
        && context.Request.Path.StartsWithSegments(admin.Root, StringComparison.OrdinalIgnoreCase);
}
