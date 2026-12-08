namespace EorProvider.Api.Infrastructure.Database.Entities;

/// <summary>Another spelling of a provider's name used by sources; used to match imports. Unique.</summary>
public sealed class ProviderAlias
{
    public int Id { get; set; }
    public int ProviderId { get; set; }
    /// <summary>Lower-case, trimmed, whitespace collapsed.</summary>
    public required string Alias { get; set; }
}
