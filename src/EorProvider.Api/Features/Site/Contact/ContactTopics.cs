using EorProvider.Api.Domain;

namespace EorProvider.Api.Features.Site.Contact;

/// <summary>
/// The contact form's topics: the slug used in <c>?topic=</c> and as the form value, the label and the stored
/// <see cref="ContactTopic"/>. Slugs are matched case-insensitively; anything else is unknown.
/// </summary>
public static class ContactTopics
{
    public static IReadOnlyList<ContactTopicOption> All { get; } =
    [
        new("listing", "List or update my company", ContactTopic.ListingInquiry),
        new("data-correction", "Correct provider data", ContactTopic.DataCorrection),
        new("other", "Something else", ContactTopic.Other),
    ];

    /// <summary>The topic for <paramref name="slug"/>; null when blank or unknown.</summary>
    public static ContactTopicOption? FromSlug(string? slug) =>
        string.IsNullOrWhiteSpace(slug)
            ? null
            : All.FirstOrDefault(t => string.Equals(t.Slug, slug.Trim(), StringComparison.OrdinalIgnoreCase));
}

/// <summary>One contact form topic.</summary>
public sealed record ContactTopicOption(string Slug, string Label, ContactTopic Topic);
