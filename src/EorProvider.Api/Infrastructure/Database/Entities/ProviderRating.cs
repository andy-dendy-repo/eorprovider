namespace EorProvider.Api.Infrastructure.Database.Entities;

/// <summary>A review-platform rating. One row per provider and platform.</summary>
public sealed class ProviderRating : IProviderFact
{
    public int Id { get; set; }
    public int ProviderId { get; set; }
    public string? SourceUrl { get; set; }
    public DateOnly? VerifiedOn { get; set; }
    public int? SourceItemId { get; set; }
    public SourceItem? SourceItem { get; set; }

    public RatingPlatform Platform { get; set; }
    /// <summary>Display only; never sorted or compared in SQL (SQLite cannot).</summary>
    public decimal Score { get; set; }
    public decimal Scale { get; set; } = 5;
    public int ReviewCount { get; set; }
}

public enum RatingPlatform { G2, Trustpilot, Capterra }
