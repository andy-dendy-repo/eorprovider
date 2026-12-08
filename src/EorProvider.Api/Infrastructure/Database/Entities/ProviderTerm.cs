namespace EorProvider.Api.Infrastructure.Database.Entities;

/// <summary>A fee or contract term. One row per provider and kind.</summary>
public sealed class ProviderTerm : IProviderFact
{
    public int Id { get; set; }
    public int ProviderId { get; set; }
    public string? SourceUrl { get; set; }
    public DateOnly? VerifiedOn { get; set; }
    public int? SourceItemId { get; set; }
    public SourceItem? SourceItem { get; set; }

    public TermKind Kind { get; set; }
    public TermStatus Status { get; set; }
    /// <summary>E.g. "1 month's gross salary plus 20%".</summary>
    public string? Text { get; set; }
}

public enum TermKind
{
    Deposit,
    SetupFee,
    OffboardingFee,
    FxMarkup,
    MinimumTerm,
    NoticePeriod,
    MinimumHeadcount,
    EarlyExitCharge,
    TransferToOwnEntity,
    VisaSponsorship,
    LabourLeasingLicence,
    OnboardingTime,
}

public enum TermStatus { NotPublished, Charged, None, Offered, NotOffered }
