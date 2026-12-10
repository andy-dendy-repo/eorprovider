using System.ComponentModel;

namespace EorProvider.Api.Features.Admin.ProviderVisibility;

/// <summary>Body of <c>PATCH /api/admin/providers/{id}/visibility</c> and the Show/Hide form (<c>Input.IsVisible</c>).</summary>
public sealed record VisibilityInput
{
    [Description("True: listed on the public site, API, MCP and SEO files. False: hidden everywhere public (404 for its page).")]
    public bool? IsVisible { get; set; }
}

/// <summary>A provider's visibility after the change.</summary>
public sealed record ProviderVisibilityResult(int Id, string? Slug, bool IsVisible);
