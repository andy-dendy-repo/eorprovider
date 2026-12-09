using System.ComponentModel;
using System.Text.RegularExpressions;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace EorProvider.Api.Features.Providers.GetProvider;

/// <summary>MCP tool <c>get_eor_provider</c>: one provider's data sheet from <see cref="GetProviderQuery"/> (same as GET /api/providers/{slug}).</summary>
[McpServerToolType]
public static partial class GetProviderTool
{
    public const string Name = "get_eor_provider";

    public const int MaxSlugLength = FieldLengths.Slug;

    [McpServerTool(
        Name = Name, Title = "Get EOR provider details",
        ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false, UseStructuredContent = true)]
    [Description(
        "Get everything published about one Employer of Record (EOR) provider: prices per service, plan and country (with the "
        + "vendor's wording, source URL and check date), countries covered and how (own entity or partner), terms such as deposits "
        + "and FX markup, review ratings, directory listings and similar providers. A null value or 'NotPublished' status means "
        + "the provider does not publish it; it is never estimated. Cite pageUrl.")]
    public static async Task<ProviderSheet> GetAsync(
        AppDbContext db,
        SiteSettings site,
        [Description("The provider's slug, e.g. 'deel': the slug field of search_eor_providers items (last segment of their pageUrl).")]
        string slug,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(site);

        var normalized = slug?.Trim().ToLowerInvariant() ?? string.Empty;
        if (normalized.Length == 0 || normalized.Length > MaxSlugLength || !SlugPattern().IsMatch(normalized))
        {
            throw new McpException(
                "slug: use lower-case letters, digits and hyphens, e.g. 'deel'. Find slugs with search_eor_providers.");
        }

        var details = await GetProviderQuery.HandleAsync(db, normalized, cancellationToken)
            ?? throw new McpException($"No provider with slug '{normalized}'. Find slugs with search_eor_providers.");
        return new ProviderSheet(site.Absolute($"/providers/{details.Slug}"), details);
    }

    /// <summary>Same pattern as the provider page route.</summary>
    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex SlugPattern();
}

/// <summary>Result of <c>get_eor_provider</c>.</summary>
/// <param name="PageUrl">The provider's page on EOR Provider; cite it.</param>
public sealed record ProviderSheet(string PageUrl, ProviderDetails Provider);
