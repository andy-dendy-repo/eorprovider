using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace EorProvider.Api.Infrastructure.Web;

/// <summary>
/// Answers 413 before antiforgery or model binding read the body when <c>Content-Length</c> is over <see cref="MaxBytes"/>.
/// Pair it with <see cref="RequestSizeLimitAttribute"/>, which makes Kestrel stop reading chunked bodies at the same size
/// (the test server ignores that one, so this check is the part the tests can see).
/// </summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class ContentLengthLimitAttribute(long maxBytes) : Attribute, IAuthorizationFilter, IOrderedFilter
{
    public long MaxBytes { get; } = maxBytes;

    /// <summary>Before the antiforgery filter (order 1000).</summary>
    public int Order => -1000;

    public void OnAuthorization(AuthorizationFilterContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.HttpContext.Request.ContentLength > MaxBytes)
        {
            context.Result = new StatusCodeResult(StatusCodes.Status413PayloadTooLarge);
        }
    }
}
