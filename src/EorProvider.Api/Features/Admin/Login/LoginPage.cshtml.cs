using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;

namespace EorProvider.Api.Features.Admin.Login;

/// <summary>
/// <c>/{Admin:Path}/login</c>: log in with the access key (config <c>Import:ApiKey</c>) and get the admin cookie; POST
/// <c>?handler=Logout</c> logs out. 404 while no key is configured. Login POSTs are rate-limited per client IP.
/// </summary>
[EnableRateLimiting(SiteRateLimits.AdminLoginPolicy)]
public sealed class LoginPageModel(IConfiguration configuration, AdminSettings admin) : PageModel
{
    [BindProperty]
    public string? Key { get; set; }

    /// <summary>Where to go after login; only admin URLs are followed, anything else goes to the admin home.</summary>
    [BindProperty(SupportsGet = true)]
    public string? ReturnUrl { get; set; }

    public IActionResult OnGet() => AccessKey.Configured(configuration) is null ? NotFound() : Page();

    public async Task<IActionResult> OnPostAsync()
    {
        var expected = AccessKey.Configured(configuration);
        if (expected is null)
        {
            return NotFound();
        }

        if (string.IsNullOrEmpty(Key) || !AccessKey.Matches(expected, Key))
        {
            ModelState.AddModelError(string.Empty, "Wrong key.");
            Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Page();
        }

        await HttpContext.SignInAsync(AdminSetup.Scheme, AdminSetup.CreatePrincipal(expected));
        return LocalRedirect(Url.IsLocalUrl(ReturnUrl) && admin.IsAdminUrl(ReturnUrl) ? ReturnUrl! : admin.Url());
    }

    public async Task<IActionResult> OnPostLogoutAsync()
    {
        await HttpContext.SignOutAsync(AdminSetup.Scheme);
        return LocalRedirect(admin.Url("login"));
    }
}
