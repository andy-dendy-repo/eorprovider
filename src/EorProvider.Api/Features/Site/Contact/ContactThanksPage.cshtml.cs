using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace EorProvider.Api.Features.Site.Contact;

/// <summary><c>/contact/thanks</c>: shown after the contact form is sent. Not indexed, never output-cached.</summary>
[NeverOutputCache]
public sealed class ContactThanksPageModel : PageModel
{
    public void OnGet() =>
        ViewData[PageMeta.ViewDataKey] = new PageMeta(
            "Message sent | EOR Provider",
            "Your message to EOR Provider was received. We reply by email. Meanwhile, compare Employer of Record providers by price and country coverage.",
            ContactPageModel.ThanksPath)
        {
            Robots = PageMeta.NoIndexRobots,
        };
}
