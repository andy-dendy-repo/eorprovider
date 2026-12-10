using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace EorProvider.Api.Features.Admin.ProviderTerms;

/// <summary>
/// A fee or contract term: the JSON body of <c>PUT /api/admin/providers/{id}/terms/{kind}</c> (the kind is in the URL) and the
/// Terms tab form (<c>Input.*</c>; the kind is the posted <c>kind</c> field).
/// </summary>
public sealed record TermInput
{
    [Description("NotPublished, Charged, None, Offered or NotOffered. Required.")]
    public string? Status { get; set; }

    [Description("The term as stated, e.g. \"1 month's gross salary plus 20%\".")]
    public string? Text { get; set; }

    [Display(Name = "Source URL")]
    [Description("Vendor page that states the term (absolute http(s) URL).")]
    public string? SourceUrl { get; set; }

    [Display(Name = "Verified on")]
    [Description("Date the term was checked (yyyy-MM-dd).")]
    public DateOnly? VerifiedOn { get; set; }
}

/// <summary>A stored term.</summary>
/// <param name="Kind">E.g. <c>Deposit</c>, <c>FxMarkup</c>.</param>
/// <param name="SourceItemId">The import that wrote it; null = entered by hand (imports never overwrite it).</param>
public sealed record TermRow(string Kind, string Status, string? Text, string? SourceUrl, DateOnly? VerifiedOn, int? SourceItemId);
