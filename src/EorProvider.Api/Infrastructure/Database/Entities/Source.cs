namespace EorProvider.Api.Infrastructure.Database.Entities;

/// <summary>A directory site we import from (besteor.co, eorselect.com, ...).</summary>
public sealed class Source
{
    public int Id { get; set; }
    /// <summary>Stable unique key, e.g. "besteor".</summary>
    public required string Key { get; set; }
    public required string Name { get; set; }
    public required string BaseUrl { get; set; }
    public SourceFormat Format { get; set; }
    public SourceStatus Status { get; set; }
    /// <summary>E.g. "CC BY 4.0".</summary>
    public string? License { get; set; }
    /// <summary>Text we must show.</summary>
    public string? Attribution { get; set; }
    public DateTimeOffset? LastImportedAt { get; set; }
    public List<SourceItem> Items { get; set; } = [];
}

public enum SourceFormat { JsonDataset, Csv, Markdown, Html }

public enum SourceStatus { Active, Down, Parked, Disabled }
