using System.ComponentModel;

namespace EorProvider.Api.Features.Admin.ProviderAliases;

/// <summary>Body of <c>POST /api/admin/providers/{id}/aliases</c> and the Aliases tab form (<c>Input.Alias</c>).</summary>
public sealed record AliasInput
{
    [Description("Another spelling of the provider's name used by sources; stored lower-case, trimmed, whitespace collapsed. Unique across providers.")]
    public string? Alias { get; set; }
}

/// <summary>A stored alias (normalized).</summary>
public sealed record AliasRow(int Id, string Alias);
