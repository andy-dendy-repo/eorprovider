using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace EorProvider.Api.Features.Site.About;

/// <summary><c>/about</c>: who runs the site, neutrality, sourcing and contact.</summary>
public sealed class AboutPageModel(SiteSettings site) : PageModel
{
    public const string Description =
        "EOR Provider is an independent comparison of Employer of Record providers built from their own published pages and public directories. No paid placement.";

    public void OnGet()
    {
        var home = site.Absolute("/");
        var page = site.Absolute("/about");
        ViewData[PageMeta.ViewDataKey] = new PageMeta("About EOR Provider: independent EOR comparison | EOR Provider", Description, "/about")
        {
            JsonLd = JsonLd.Graph(
            [
                JsonLd.Node("Organization",
                    ("@id", home + "#org"), ("name", SiteSettings.SiteName), ("url", home), ("email", SiteSettings.ContactEmail)),
                JsonLd.Node("AboutPage",
                    ("@id", page), ("url", page), ("name", "About EOR Provider"), ("description", Description),
                    ("about", new Dictionary<string, object?> { ["@id"] = home + "#org" })),
            ]),
        };
    }
}
