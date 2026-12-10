using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.Api.Features.Site.Contact;

/// <summary>
/// <c>/contact</c>: the contact form. <c>?topic=</c> (a <see cref="ContactTopics"/> slug) and <c>?provider=</c> (a visible
/// provider's slug) prefill it; unknown values are ignored. POST stores a <see cref="ContactMessage"/> and answers
/// <c>303</c> to <see cref="ThanksPath"/>; invalid input answers 400 with field errors; a filled honeypot field
/// (<c>website</c>) is redirected the same way without saving. POSTs are rate-limited per client IP; the page is never
/// output-cached (it carries an antiforgery token).
/// </summary>
[EnableRateLimiting(SiteRateLimits.ContactPolicy)]
[NeverOutputCache]
[RequestSizeLimit(MaxRequestBytes)]
[ContentLengthLimit(MaxRequestBytes)]
public sealed partial class ContactPageModel(AppDbContext db, SiteSettings site, TimeProvider clock, ILogger<ContactPageModel> logger) : PageModel
{
    /// <summary>Largest accepted request body; a full 5000-character non-ASCII message URL-encodes to about 45 KB.</summary>
    public const int MaxRequestBytes = 128 * 1024;

    public const string Path = "/contact";

    public const string ThanksPath = "/contact/thanks";

    /// <summary>Form name of the honeypot field: hidden from people, filled in by naive bots.</summary>
    public const string HoneypotField = "website";

    public const string Description =
        $"Contact EOR Provider to list your company, correct provider data or ask a question. Use the form or email {SiteSettings.ContactEmail}. Listing is free.";

    [BindProperty]
    public ContactInput Input { get; set; } = new();

    [BindProperty(Name = HoneypotField)]
    public string? Honeypot { get; set; }

    /// <summary>Visible providers with a slug, by name, for the optional provider list.</summary>
    public IReadOnlyList<ContactProviderOption> Providers { get; private set; } = [];

    public async Task OnGetAsync(string? topic, string? provider, CancellationToken cancellationToken)
    {
        Providers = await LoadProvidersAsync(cancellationToken);
        Input.Topic = ContactTopics.FromSlug(topic)?.Slug;
        Input.Provider = FindProvider(provider)?.Slug;
        SetMeta();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(Honeypot))
        {
            LogHoneypotFilled(logger);
            return SeeThanks();
        }

        Input.Trim();
        ModelState.Clear();
        TryValidateModel(Input, nameof(Input));

        Providers = await LoadProvidersAsync(cancellationToken);
        var topic = ContactTopics.FromSlug(Input.Topic);
        if (Input.Topic is not null && topic is null)
        {
            ModelState.AddModelError($"{nameof(Input)}.{nameof(ContactInput.Topic)}", "Choose a topic from the list.");
        }

        var provider = FindProvider(Input.Provider);
        if (Input.Provider is not null && provider is null)
        {
            ModelState.AddModelError($"{nameof(Input)}.{nameof(ContactInput.Provider)}", "Choose a provider from the list.");
        }

        if (!ModelState.IsValid || topic is null)
        {
            SetMeta();
            Response.StatusCode = StatusCodes.Status400BadRequest;
            return Page();
        }

        db.ContactMessages.Add(new ContactMessage
        {
            Name = Input.Name!,
            Email = Input.Email!,
            Company = Input.Company,
            Topic = topic.Topic,
            ProviderId = provider?.Id,
            Message = Input.Message!,
            CreatedAt = clock.GetUtcNow().UtcDateTime,
        });
        await db.SaveChangesAsync(cancellationToken);
        return SeeThanks();
    }

    /// <summary>303 See Other to the thank-you page (post/redirect/get).</summary>
    private StatusCodeResult SeeThanks()
    {
        Response.Headers.Location = ThanksPath;
        return StatusCode(StatusCodes.Status303SeeOther);
    }

    private ContactProviderOption? FindProvider(string? slug) =>
        string.IsNullOrWhiteSpace(slug)
            ? null
            : Providers.FirstOrDefault(p => string.Equals(p.Slug, slug.Trim(), StringComparison.OrdinalIgnoreCase));

    private async Task<IReadOnlyList<ContactProviderOption>> LoadProvidersAsync(CancellationToken cancellationToken) =>
        await db.Providers.AsNoTracking()
            .Where(p => p.Slug != null)
            .OrderBy(p => p.Name)
            .Select(p => new ContactProviderOption(p.Id, p.Slug!, p.Name))
            .ToListAsync(cancellationToken);

    private void SetMeta()
    {
        var home = site.Absolute("/");
        var page = site.Absolute(Path);
        ViewData[PageMeta.ViewDataKey] = new PageMeta("Contact EOR Provider: listing and data corrections | EOR Provider", Description, Path)
        {
            JsonLd = JsonLd.Graph(
            [
                JsonLd.Node("Organization",
                    ("@id", home + "#org"), ("name", SiteSettings.SiteName), ("url", home), ("email", SiteSettings.ContactEmail)),
                JsonLd.Node("ContactPage",
                    ("@id", page), ("url", page), ("name", "Contact EOR Provider"), ("description", Description),
                    ("about", new Dictionary<string, object?> { ["@id"] = home + "#org" })),
            ]),
        };
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Contact form honeypot filled; message dropped.")]
    private static partial void LogHoneypotFilled(ILogger logger);
}

/// <summary>A visible provider offered in the contact form's provider list.</summary>
public sealed record ContactProviderOption(int Id, string Slug, string Name);
