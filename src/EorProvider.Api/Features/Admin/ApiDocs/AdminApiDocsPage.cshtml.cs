using Microsoft.AspNetCore.Mvc.RazorPages;

namespace EorProvider.Api.Features.Admin.ApiDocs;

/// <summary>
/// <c>/{Admin:Path}/swagger</c>: Swagger UI for the admin API (assets from the public <c>/swagger/</c> UI), loading the admin
/// document from <c>/{Admin:Path}/openapi.json</c> with the login cookie. "Authorize" takes the access key for Try it out.
/// </summary>
public sealed class AdminApiDocsPageModel : PageModel
{
    public void OnGet() => ViewData["Title"] = "Admin API";
}
