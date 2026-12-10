using System.Globalization;
using System.Net;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace EorProvider.Api.Infrastructure.Web;

/// <summary>Rate limiter setup and the policy names the public API endpoints, the admin login and the contact form use.</summary>
public static class SiteRateLimits
{
    /// <summary>Fixed window per client IP: <c>RateLimit:PermitPerMinute</c> requests (default 60) per minute, no queue.</summary>
    public const string PublicApiPolicy = "public-api";

    /// <summary>Admin login: POSTs limited to <see cref="AdminLoginPermitPerMinute"/> per client IP per minute; GETs are not limited.</summary>
    public const string AdminLoginPolicy = "admin-login";

    public const int AdminLoginPermitPerMinute = 10;

    /// <summary>
    /// Contact form: POSTs limited to <see cref="ContactPermitLimit"/> per client IP per <see cref="ContactWindowMinutes"/>
    /// minutes; GETs are not limited.
    /// </summary>
    public const string ContactPolicy = "contact";

    public const int ContactPermitLimit = 5;

    public const int ContactWindowMinutes = 10;

    public static IServiceCollection AddSiteRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        var permitPerMinute = configuration.GetValue("RateLimit:PermitPerMinute", 60);
        if (permitPerMinute < 1)
        {
            throw new InvalidOperationException("RateLimit:PermitPerMinute must be at least 1.");
        }

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = (context, _) =>
            {
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    var seconds = Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds));
                    context.HttpContext.Response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);
                }

                return ValueTask.CompletedTask;
            };

            options.AddPolicy(PublicApiPolicy, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(GetClientIp(httpContext), _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = permitPerMinute,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                    AutoReplenishment = true,
                }));

            options.AddPolicy(AdminLoginPolicy, httpContext => HttpMethods.IsPost(httpContext.Request.Method)
                ? RateLimitPartition.GetFixedWindowLimiter(GetClientIp(httpContext), _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = AdminLoginPermitPerMinute,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                    AutoReplenishment = true,
                })
                : RateLimitPartition.GetNoLimiter(string.Empty));

            options.AddPolicy(ContactPolicy, httpContext => HttpMethods.IsPost(httpContext.Request.Method)
                ? RateLimitPartition.GetFixedWindowLimiter(GetClientIp(httpContext), _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = ContactPermitLimit,
                    Window = TimeSpan.FromMinutes(ContactWindowMinutes),
                    QueueLimit = 0,
                    AutoReplenishment = true,
                })
                : RateLimitPartition.GetNoLimiter(string.Empty));
        });

        return services;
    }

    /// <summary>
    /// The client IP: <c>CF-Connecting-IP</c> when present and valid, else the connection's remote address, else "unknown".
    /// The header is trusted only because Caddy strips it from requests that don't come from Cloudflare's IP ranges
    /// (see <c>deploy/setup.sh</c>); behind any other proxy it would be client-controlled.
    /// </summary>
    private static string GetClientIp(HttpContext httpContext)
    {
        var header = httpContext.Request.Headers["CF-Connecting-IP"].ToString();
        if (IPAddress.TryParse(header, out var cloudflareIp))
        {
            return cloudflareIp.ToString();
        }

        return httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    }
}
