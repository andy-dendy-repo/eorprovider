namespace EorProvider.Api.Infrastructure.Database.Entities;

/// <summary>Append-only: written only when the content hash of a <see cref="SourceItem"/> changes.</summary>
public sealed class SourceItemVersion
{
    public int Id { get; set; }
    public int SourceItemId { get; set; }
    public SourceItem SourceItem { get; set; } = null!;
    public required string ContentHash { get; set; }
    /// <summary>Normalized provider payload JSON.</summary>
    public required string Payload { get; set; }
    public DateTimeOffset FetchedAt { get; set; }
}
