using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.OutputCaching;

namespace EorProvider.Api.Infrastructure.Web;

/// <summary>
/// Admin pages (<c>Features/Admin/</c>): mounted under <c>/{Admin:Path}/</c> (no routes when unset), cookie login with the
/// access key (<see cref="AccessKey"/>), <c>no-store</c> and <c>noindex</c> headers, never output-cached. Also persists data
/// protection keys when <c>DataProtection:KeysPath</c> is set, so deploys keep sessions and open forms valid.
/// </summary>
public static class AdminSetup
{
    /// <summary>Cookie authentication scheme of the admin pages (the app's default scheme).</summary>
    public const string Scheme = "Admin";

    /// <summary>Claim holding <see cref="AccessKey.Fingerprint"/> of the key used to log in.</summary>
    public const string KeyClaim = "eorprovider:key";

    /// <summary>Razor Pages folder (relative to <c>/Features</c>) of the admin slices.</summary>
    private const string Folder = "/Admin";

    /// <summary>Page path of the login page, the only admin page open to anonymous users.</summary>
    private const string LoginPage = "/Admin/Login/LoginPage";

    private const string CookieName = "eorprovider_admin";

    public static IServiceCollection AddAdmin(this IServiceCollection services, IConfiguration configuration)
    {
        var admin = new AdminSettings(configuration["Admin:Path"]);
        services.AddSingleton(admin);

        var keysPath = configuration["DataProtection:KeysPath"];
        if (!string.IsNullOrWhiteSpace(keysPath))
        {
            services.AddDataProtection()
                .PersistKeysToFileSystem(new DirectoryInfo(keysPath))
                .SetApplicationName("eorprovider");
        }

        services.AddAuthentication(Scheme).AddCookie(Scheme, options =>
        {
            options.Cookie.Name = CookieName;
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest; // Secure behind Caddy/Cloudflare (X-Forwarded-Proto)
            options.ExpireTimeSpan = TimeSpan.FromHours(8);
            options.SlidingExpiration = true;
            if (admin.Enabled)
            {
                options.Cookie.Path = admin.Root;
                options.LoginPath = admin.Root + "/login";
                options.AccessDeniedPath = admin.Root + "/login";
            }

            options.Events.OnValidatePrincipal = ValidateKeyAsync;
        });
        services.AddAuthorization();

        services.Configure<RazorPagesOptions>(options =>
        {
            options.Conventions.AuthorizeFolder(Folder);
            options.Conventions.AllowAnonymousToPage(LoginPage);
            options.Conventions.AddFolderRouteModelConvention(Folder, model => MountUnderAdminPath(model, admin.Path));
            options.Conventions.AddFolderApplicationModelConvention(Folder, model => model.Filters.Add(new AdminResponseHeadersFilter()));
        });

        return services;
    }

    /// <summary>The principal for a successful login with <paramref name="key"/>.</summary>
    public static ClaimsPrincipal CreatePrincipal(string key) =>
        new(new ClaimsIdentity([new Claim(KeyClaim, AccessKey.Fingerprint(key))], Scheme));

    /// <summary>
    /// <c>Finally</c> convention for <c>MapRazorPages()</c>: removes output cache policies from admin page endpoints, so the
    /// site-wide <c>CacheOutput(SiteCache.PagesPolicy)</c> never applies to them (with no policy, nothing is cached).
    /// </summary>
    public static void NeverCacheAdminPages(EndpointBuilder endpoint)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        if (!endpoint.Metadata.OfType<PageActionDescriptor>().Any(IsAdminPage))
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

    private static bool IsAdminPage(PageActionDescriptor page) =>
        page.ViewEnginePath.StartsWith(Folder + "/", StringComparison.Ordinal);

    /// <summary>
    /// Admin pages use relative <c>@page</c> templates (<c>"login"</c>, <c>"providers/{id:int}/delete"</c>, none for the home);
    /// this rewrites each route from <c>Admin/Slice/XxxPage/{template}</c> to <c>{adminPath}/{template}</c>. Without a path the
    /// pages get no route at all.
    /// </summary>
    private static void MountUnderAdminPath(PageRouteModel model, string? adminPath)
    {
        if (adminPath is null)
        {
            model.Selectors.Clear();
            return;
        }

        var pageRoute = model.ViewEnginePath.TrimStart('/');
        foreach (var selector in model.Selectors)
        {
            var template = selector.AttributeRouteModel?.Template;
            string relative;
            if (template == pageRoute)
            {
                relative = string.Empty;
            }
            else if (template is not null && template.StartsWith(pageRoute + "/", StringComparison.Ordinal))
            {
                relative = template[(pageRoute.Length + 1)..];
            }
            else
            {
                throw new InvalidOperationException(
                    $"Admin page {model.ViewEnginePath} must use a relative @page template (it is mounted under Admin:Path).");
            }

            selector.AttributeRouteModel!.Template = AttributeRouteModel.CombineTemplates(adminPath, relative);
        }
    }

    /// <summary>Rejects a cookie whose key fingerprint no longer matches the configured key (rotated or removed) and signs out.</summary>
    private static async Task ValidateKeyAsync(CookieValidatePrincipalContext context)
    {
        var key = AccessKey.Configured(context.HttpContext.RequestServices.GetRequiredService<IConfiguration>());
        var fingerprint = context.Principal?.FindFirst(KeyClaim)?.Value;
        if (key is null || !AccessKey.FingerprintMatches(key, fingerprint))
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(Scheme);
        }
    }

    /// <summary>
    /// <c>Cache-Control: no-store</c>, <c>X-Robots-Tag: noindex, nofollow</c> and <c>Referrer-Policy: no-referrer</c> (links
    /// to public pages must not hand the admin URL to analytics as the referrer) on every admin page response. Set when the
    /// response starts, so they win over the <c>no-cache, no-store</c> antiforgery writes for pages with forms.
    /// </summary>
    private sealed class AdminResponseHeadersFilter : IResourceFilter
    {
        public void OnResourceExecuting(ResourceExecutingContext context)
        {
            var response = context.HttpContext.Response;
            response.OnStarting(() =>
            {
                response.Headers.CacheControl = "no-store";
                response.Headers["X-Robots-Tag"] = "noindex, nofollow";
                response.Headers["Referrer-Policy"] = "no-referrer";
                return Task.CompletedTask;
            });
        }

        public void OnResourceExecuted(ResourceExecutedContext context)
        {
        }
    }
}
