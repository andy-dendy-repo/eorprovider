using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.Api.Features.Admin.ProviderRatings;

/// <summary>
/// A provider's review-platform ratings (one row per platform), shared by the admin ratings page and
/// <c>/api/admin/providers/{id}/ratings/{platform}</c>. A row written here is manual (<c>SourceItemId</c> null): imports never
/// overwrite it. Writes set the provider's <c>UpdatedAt</c> and evict the public pages.
/// </summary>
public static class ProviderRatingsHandler
{
    /// <summary>Largest accepted rating scale (e.g. 5 or 10).</summary>
    public const decimal MaxScale = 100;

    public static async Task<IReadOnlyList<ProviderRatingRow>> ListAsync(AppDbContext db, int providerId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        var rows = await db.ProviderRatings.AsNoTracking()
            .Where(f => f.ProviderId == providerId)
            .Select(f => new { f.Id, f.Platform, f.Score, f.Scale, f.ReviewCount, f.SourceUrl, f.VerifiedOn, Manual = f.SourceItemId == null })
            .ToListAsync(cancellationToken);
        return rows
            .OrderBy(f => f.Platform)
            .Select(f => new ProviderRatingRow(
                f.Id, ApiEnums.Name(f.Platform), f.Score, f.Scale, f.ReviewCount, f.SourceUrl, f.VerifiedOn, f.Manual))
            .ToList();
    }

    /// <summary>Creates or replaces the provider's rating on <paramref name="platform"/> (kebab-case <see cref="RatingPlatform"/>).</summary>
    public static async Task<WriteResult<ProviderRatingRow>> UpsertAsync(
        AppDbContext db,
        IOutputCacheStore outputCache,
        int providerId,
        string? platform,
        ProviderRatingRequest request,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(request);
        if (!await AdminProviders.ExistsAsync(db, providerId, cancellationToken))
        {
            return WriteResult.NotFound<ProviderRatingRow>();
        }

        var errors = new FieldErrors();
        var ratingPlatform = errors.Enum(platform, "platform", default(RatingPlatform), required: true);
        var scale = request.Scale ?? 5;
        if (scale is <= 0 or > MaxScale)
        {
            errors.Add("scale", $"Must be greater than 0 and at most {MaxScale}.");
        }

        if (request.Score is not { } score)
        {
            errors.Add("score", "Required.");
            score = 0;
        }
        else if (score < 0 || score > scale)
        {
            errors.Add("score", "Must be between 0 and the scale.");
        }

        var reviewCount = request.ReviewCount ?? 0;
        if (reviewCount < 0)
        {
            errors.Add("reviewCount", "Must not be negative.");
        }

        var sourceUrl = errors.HttpUrl(request.SourceUrl, "sourceUrl", FieldLengths.Url);
        if (errors.Any)
        {
            return WriteResult.Invalid<ProviderRatingRow>(errors);
        }

        var row = await db.ProviderRatings
            .FirstOrDefaultAsync(f => f.ProviderId == providerId && f.Platform == ratingPlatform, cancellationToken);
        var created = row is null;
        if (row is null)
        {
            row = new ProviderRating { ProviderId = providerId, Platform = ratingPlatform };
            db.ProviderRatings.Add(row);
        }

        row.Score = score;
        row.Scale = scale;
        row.ReviewCount = reviewCount;
        row.SourceUrl = sourceUrl;
        row.VerifiedOn = request.VerifiedOn;
        row.SourceItemId = null; // manual from now on: imports leave it alone
        await db.SaveChangesAsync(cancellationToken);
        await AdminProviders.ChangedAsync(db, outputCache, providerId, now, cancellationToken);

        return WriteResult.Saved(
            new ProviderRatingRow(
                row.Id, ApiEnums.Name(row.Platform), row.Score, row.Scale, row.ReviewCount, row.SourceUrl, row.VerifiedOn, true),
            created);
    }

    /// <summary>Removes the provider's rating on <paramref name="platform"/>; false when the provider, platform or row does not exist.</summary>
    public static async Task<bool> DeleteAsync(
        AppDbContext db, IOutputCacheStore outputCache, int providerId, string? platform, DateTimeOffset now, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        if (!ApiEnums.TryParse<RatingPlatform>(platform, out var ratingPlatform)
            || !await AdminProviders.ExistsAsync(db, providerId, cancellationToken))
        {
            return false;
        }

        var deleted = await db.ProviderRatings
            .Where(f => f.ProviderId == providerId && f.Platform == ratingPlatform)
            .ExecuteDeleteAsync(cancellationToken);
        if (deleted == 0)
        {
            return false;
        }

        await AdminProviders.ChangedAsync(db, outputCache, providerId, now, cancellationToken);
        return true;
    }
}

/// <summary>Body of <c>PUT /api/admin/providers/{id}/ratings/{platform}</c> (and the admin ratings form).</summary>
public sealed class ProviderRatingRequest
{
    [System.ComponentModel.Description("Required, between 0 and scale, e.g. 4.6.")]
    public decimal? Score { get; set; }

    [System.ComponentModel.Description("Default 5.")]
    public decimal? Scale { get; set; }

    [System.ComponentModel.Description("Default 0.")]
    public int? ReviewCount { get; set; }

    [System.ComponentModel.Description("The review page.")]
    public string? SourceUrl { get; set; }

    public DateOnly? VerifiedOn { get; set; }
}

/// <summary>A rating. <c>manual</c>: entered by hand, never overwritten by imports.</summary>
public sealed record ProviderRatingRow(
    int Id, string Platform, decimal Score, decimal Scale, int ReviewCount, string? SourceUrl, DateOnly? VerifiedOn, bool Manual);
