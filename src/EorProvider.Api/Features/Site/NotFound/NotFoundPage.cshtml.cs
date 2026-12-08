using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace EorProvider.Api.Features.Site.NotFound;

/// <summary>
/// Friendly body for empty error responses outside <c>/api</c> (status code pages re-execute here). Keeps the original status code;
/// a direct request answers 404.
/// </summary>
public sealed class NotFoundPageModel : PageModel
{
    public int Status { get; private set; } = StatusCodes.Status404NotFound;

    public void OnGet()
    {
        Status = HttpContext.Features.Get<IStatusCodeReExecuteFeature>()?.OriginalStatusCode ?? StatusCodes.Status404NotFound;
        Response.StatusCode = Status;
        var title = Status == StatusCodes.Status404NotFound ? "Page not found" : "Request could not be completed";
        ViewData[PageMeta.ViewDataKey] = new PageMeta(
            $"{title} | {SiteSettings.SiteName}",
            "This page does not exist on EOR Provider. Browse the comparison of Employer of Record providers instead.",
            null)
        {
            Robots = PageMeta.NoIndexRobots,
        };
    }
}
