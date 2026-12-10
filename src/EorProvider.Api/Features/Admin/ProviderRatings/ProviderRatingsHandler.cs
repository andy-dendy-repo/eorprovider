using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.Api.Features.Admin.ProviderRatings;

/// <summary>
/// Lists, upserts (by platform) and deletes a provider's review-platform ratings. Shared by the admin API and the Ratings tab.
/// Platforms are enum names (case-insensitive). Rows written here are manual (<c>SourceItemId</c> null).
/// </summary>
public static class ProviderRatingsHandler
{
    public const decimal MaxScale = 100;

    public static async Task<AdminResult<IReadOnlyList<RatingRow>>> ListAsync(AppDbContext db, int id, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        if (!await db.Providers.IgnoreQueryFilters().AnyAsync(p => p.Id == id, cancellationToken))
        {
            return AdminResult.NotFound<IReadOnlyList<RatingRow>>();
        }

        var ratings = await db.ProviderRatings.IgnoreQueryFilters().AsNoTracking()
            .Where(r => r.ProviderId == id)
            .ToListAsync(cancellationToken);
        IReadOnlyList<RatingRow> rows = ratings.OrderBy(r => r.Platform).Select(ToRow).ToList();
        return AdminResult.Ok(rows);
    }

    public static async Task<AdminResult<RatingRow>> UpsertAsync(
        AppDbContext db,
        IOutputCacheStore outputCache,
        TimeProvider clock,
        int id,
        string? platform,
        RatingInput? input,
        CancellationToken cancellationToken)
    {
        var provider = await AdminWrites.FindProviderAsync(db, id, cancellationToken);
        if (provider is null)
        {
            return AdminResult.NotFound<RatingRow>();
        }

        var errors = new AdminErrors();
        var ratingPlatform = errors.EnumValue<RatingPlatform>(platform, "platform");
        if (input is null)
        {
            errors.Add("body", "A JSON body is required.");
            return AdminResult.Invalid<RatingRow>(errors.Result);
        }

        var scale = input.Scale ?? 5;
        if (scale <= 0 || scale > MaxScale)
        {
            errors.Add("scale", $"Must be greater than 0 and at most {MaxScale}.");
        }

        if (input.Score is not { } score)
        {
            errors.Add("score", "Required.");
            score = 0;
        }
        else if (score < 0 || score > scale)
        {
            errors.Add("score", "Must be between 0 and the scale.");
        }

        errors.Range(input.ReviewCount, "reviewCount", 0, int.MaxValue);
        var sourceUrl = errors.Url(input.SourceUrl, "sourceUrl", FieldLengths.Url);
        if (errors.Any)
        {
            return AdminResult.Invalid<RatingRow>(errors.Result);
        }

        var rating = await db.ProviderRatings.IgnoreQueryFilters()
            .FirstOrDefaultAsync(r => r.ProviderId == id && r.Platform == ratingPlatform, cancellationToken);
        if (rating is null)
        {
            rating = new ProviderRating { ProviderId = id, Platform = ratingPlatform!.Value };
            db.ProviderRatings.Add(rating);
        }

        rating.Score = score;
        rating.Scale = scale;
        rating.ReviewCount = input.ReviewCount ?? 0;
        rating.SourceUrl = sourceUrl;
        rating.VerifiedOn = input.VerifiedOn;
        rating.SourceItemId = null; // manual from now on: imports never overwrite it
        await AdminWrites.SaveAsync(db, provider, outputCache, clock, cancellationToken);
        return AdminResult.Ok(ToRow(rating));
    }

    public static async Task<AdminResult<string>> DeleteAsync(
        AppDbContext db, IOutputCacheStore outputCache, TimeProvider clock, int id, string? platform, CancellationToken cancellationToken)
    {
        var provider = await AdminWrites.FindProviderAsync(db, id, cancellationToken);
        var rating = provider is null || !AdminErrors.TryParseEnum<RatingPlatform>(platform, out var ratingPlatform)
            ? null
            : await db.ProviderRatings.IgnoreQueryFilters()
                .FirstOrDefaultAsync(r => r.ProviderId == id && r.Platform == ratingPlatform, cancellationToken);
        if (provider is null || rating is null)
        {
            return AdminResult.NotFound<string>();
        }

        db.ProviderRatings.Remove(rating);
        await AdminWrites.SaveAsync(db, provider, outputCache, clock, cancellationToken);
        return AdminResult.Ok(rating.Platform.ToString());
    }

    private static RatingRow ToRow(ProviderRating r) =>
        new(r.Platform.ToString(), r.Score, r.Scale, r.ReviewCount, r.SourceUrl, r.VerifiedOn, r.SourceItemId);
}
