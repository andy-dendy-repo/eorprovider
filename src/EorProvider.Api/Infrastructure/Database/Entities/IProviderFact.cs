namespace EorProvider.Api.Infrastructure.Database.Entities;

/// <summary>Fields every canonical provider fact carries. A plain interface: each fact is its own table, no EF inheritance.</summary>
public interface IProviderFact
{
    int Id { get; set; }
    int ProviderId { get; set; }
    /// <summary>The vendor page that states the fact (what we cite).</summary>
    string? SourceUrl { get; set; }
    DateOnly? VerifiedOn { get; set; }
    /// <summary>The import that wrote the fact; null = entered by hand (never overwritten by imports).</summary>
    int? SourceItemId { get; set; }
}
