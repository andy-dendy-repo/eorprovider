using System.ComponentModel;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.OutputCaching;
using ModelContextProtocol.Server;

namespace EorProvider.Api.Features.Admin.ProviderRatings;

/// <summary>
/// Admin MCP tools over a provider's review ratings (<c>admin_list_ratings</c>, <c>admin_set_rating</c>,
/// <c>admin_delete_rating</c>), through <see cref="ProviderRatingsHandler"/> like <c>/api/admin/providers/{id}/ratings</c>.
/// </summary>
[McpServerToolType]
public static class ProviderRatingsTool
{
    public const string ListName = "admin_list_ratings";
    public const string SetName = "admin_set_rating";
    public const string DeleteName = "admin_delete_rating";

    [McpServerTool(
        Name = ListName, Title = "List provider ratings",
        ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("List a provider's review-platform ratings: platform, score, scale, review count, source URL and check date.")]
    public static async Task<IReadOnlyList<RatingRow>> ListAsync(
        AppDbContext db,
        [Description("Provider id from admin_list_providers.")] int providerId,
        CancellationToken cancellationToken = default) =>
        (await ProviderRatingsHandler.ListAsync(db, providerId, cancellationToken)).ToToolResult(ProviderNotFound(providerId));

    [McpServerTool(
        Name = SetName, Title = "Set provider rating",
        ReadOnly = false, Idempotent = true, Destructive = true, OpenWorld = false, UseStructuredContent = true)]
    [Description(
        "Add or replace one rating (upsert by platform; a stored rating is fully replaced). Take score, scale and review count "
        + "from the provider's page on the platform and give that page as sourceUrl, with verifiedOn.")]
    public static async Task<RatingRow> SetAsync(
        AppDbContext db,
        IOutputCacheStore outputCache,
        TimeProvider clock,
        [Description("Provider id from admin_list_providers.")] int providerId,
        [Description("G2, Trustpilot or Capterra.")] string platform,
        [Description("The rating.")] RatingInput rating,
        CancellationToken cancellationToken = default) =>
        (await ProviderRatingsHandler.UpsertAsync(db, outputCache, clock, providerId, platform, rating, cancellationToken))
            .ToToolResult(ProviderNotFound(providerId));

    [McpServerTool(
        Name = DeleteName, Title = "Delete provider rating",
        ReadOnly = false, Idempotent = true, Destructive = true, OpenWorld = false)]
    [Description("Delete one stored rating of a provider.")]
    public static async Task<string> DeleteAsync(
        AppDbContext db,
        IOutputCacheStore outputCache,
        TimeProvider clock,
        [Description("Provider id from admin_list_providers.")] int providerId,
        [Description("G2, Trustpilot or Capterra.")] string platform,
        CancellationToken cancellationToken = default)
    {
        var deleted = (await ProviderRatingsHandler.DeleteAsync(db, outputCache, clock, providerId, platform, cancellationToken))
            .ToToolResult($"Provider {providerId} has no '{platform}' rating (or no provider with that id). See admin_list_ratings.");
        return $"Deleted rating {deleted} of provider {providerId}.";
    }

    private static string ProviderNotFound(int providerId) => $"No provider with id {providerId}. Find ids with admin_list_providers.";
}
