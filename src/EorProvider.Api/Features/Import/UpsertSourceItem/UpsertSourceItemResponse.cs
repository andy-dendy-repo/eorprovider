namespace EorProvider.Api.Features.Import.UpsertSourceItem;

/// <summary>Result of an upsert. <see cref="Status"/> is one of <see cref="UpsertStatus"/>.</summary>
public sealed record UpsertSourceItemResponse(int SourceItemId, int? ProviderId, string ContentHash, string Status);

public static class UpsertStatus
{
    public const string Created = "created";
    public const string Changed = "changed";
    public const string Unchanged = "unchanged";
}
