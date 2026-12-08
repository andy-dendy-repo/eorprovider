namespace EorProvider.Api.Infrastructure.Database.Entities;

/// <summary>One origin page or dataset record, tracked by URL and content hash.</summary>
public sealed class SourceItem
{
    public int Id { get; set; }
    public int SourceId { get; set; }
    public Source Source { get; set; } = null!;
    /// <summary>Canonical URL; unique with <see cref="SourceId"/>.</summary>
    public required string Url { get; set; }
    /// <summary>Slug or id at the source.</summary>
    public string? ExternalId { get; set; }
    public SourceItemType Type { get; set; }
    /// <summary>SHA-256 lowercase hex of the normalized payload.</summary>
    public required string ContentHash { get; set; }
    public SourceItemState State { get; set; }
    public int? HttpStatus { get; set; }
    public string? ETag { get; set; }
    public DateTimeOffset FirstSeenAt { get; set; }
    public DateTimeOffset LastFetchedAt { get; set; }
    public DateTimeOffset LastChangedAt { get; set; }
    /// <summary>Null until matched (or when the provider was deleted).</summary>
    public int? ProviderId { get; set; }
    public Provider? Provider { get; set; }
    public List<SourceItemVersion> Versions { get; set; } = [];
}

public enum SourceItemType { ProviderProfile, ProviderCountryFee, CountryPage, DatasetRecord }

public enum SourceItemState { Active, Gone, Error }
