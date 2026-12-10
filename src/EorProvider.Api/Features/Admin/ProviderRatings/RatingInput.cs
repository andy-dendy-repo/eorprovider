using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace EorProvider.Api.Features.Admin.ProviderRatings;

/// <summary>
/// A review-platform rating: the JSON body of <c>PUT /api/admin/providers/{id}/ratings/{platform}</c> (the platform is in the
/// URL) and the Ratings tab form (<c>Input.*</c>; the platform is the posted <c>platform</c> field).
/// </summary>
public sealed record RatingInput
{
    [Description("Score, 0 to the scale. Required.")]
    public decimal? Score { get; set; }

    [Description("Top of the scale, greater than 0; default 5.")]
    public decimal? Scale { get; set; }

    [Display(Name = "Review count")]
    [Description("Number of reviews, >= 0; default 0.")]
    public int? ReviewCount { get; set; }

    [Display(Name = "Source URL")]
    [Description("The provider's page on the platform (absolute http(s) URL).")]
    public string? SourceUrl { get; set; }

    [Display(Name = "Verified on")]
    [Description("Date the rating was checked (yyyy-MM-dd).")]
    public DateOnly? VerifiedOn { get; set; }
}

/// <summary>A stored rating.</summary>
/// <param name="Platform"><c>G2</c>, <c>Trustpilot</c> or <c>Capterra</c>.</param>
/// <param name="SourceItemId">The import that wrote it; null = entered by hand (imports never overwrite it).</param>
public sealed record RatingRow(
    string Platform, decimal Score, decimal Scale, int ReviewCount, string? SourceUrl, DateOnly? VerifiedOn, int? SourceItemId);
