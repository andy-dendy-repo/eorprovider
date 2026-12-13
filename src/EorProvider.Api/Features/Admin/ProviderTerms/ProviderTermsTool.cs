using System.ComponentModel;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.OutputCaching;
using ModelContextProtocol.Server;

namespace EorProvider.Api.Features.Admin.ProviderTerms;

/// <summary>
/// Admin MCP tools over a provider's fees and terms (<c>admin_list_terms</c>, <c>admin_set_term</c>, <c>admin_delete_term</c>),
/// through <see cref="ProviderTermsHandler"/> like <c>/api/admin/providers/{id}/terms</c>.
/// </summary>
[McpServerToolType]
public static class ProviderTermsTool
{
    public const string ListName = "admin_list_terms";
    public const string SetName = "admin_set_term";
    public const string DeleteName = "admin_delete_term";

    /// <summary><see cref="Domain.TermKind"/> names.</summary>
    public const string KindNames =
        "Deposit, SetupFee, OffboardingFee, FxMarkup, MinimumTerm, NoticePeriod, MinimumHeadcount, EarlyExitCharge, "
        + "TransferToOwnEntity, VisaSponsorship, LabourLeasingLicence, OnboardingTime";

    [McpServerTool(
        Name = ListName, Title = "List provider terms",
        ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("List a provider's stored fees and terms (deposit, FX markup, minimum term, ...): kind, status, text as stated, source URL and check date.")]
    public static async Task<IReadOnlyList<TermRow>> ListAsync(
        AppDbContext db,
        [Description("Provider id from admin_list_providers.")] int providerId,
        CancellationToken cancellationToken = default) =>
        (await ProviderTermsHandler.ListAsync(db, providerId, cancellationToken)).ToToolResult(ProviderNotFound(providerId));

    [McpServerTool(
        Name = SetName, Title = "Set provider term",
        ReadOnly = false, Idempotent = true, Destructive = true, OpenWorld = false, UseStructuredContent = true)]
    [Description(
        "Add or replace one fee or term (upsert by kind; a stored term is fully replaced). Quote the provider's wording in "
        + "text and give the sourceUrl of the page that states it and verifiedOn.")]
    public static async Task<TermRow> SetAsync(
        AppDbContext db,
        IOutputCacheStore outputCache,
        TimeProvider clock,
        [Description("Provider id from admin_list_providers.")] int providerId,
        [Description("Term kind, one of: " + KindNames + ".")] string kind,
        [Description("The term.")] TermInput term,
        CancellationToken cancellationToken = default) =>
        (await ProviderTermsHandler.UpsertAsync(db, outputCache, clock, providerId, kind, term, cancellationToken))
            .ToToolResult(ProviderNotFound(providerId));

    [McpServerTool(
        Name = DeleteName, Title = "Delete provider term",
        ReadOnly = false, Idempotent = true, Destructive = true, OpenWorld = false)]
    [Description("Delete one stored fee or term of a provider.")]
    public static async Task<string> DeleteAsync(
        AppDbContext db,
        IOutputCacheStore outputCache,
        TimeProvider clock,
        [Description("Provider id from admin_list_providers.")] int providerId,
        [Description("Term kind, one of: " + KindNames + ".")] string kind,
        CancellationToken cancellationToken = default)
    {
        var deleted = (await ProviderTermsHandler.DeleteAsync(db, outputCache, clock, providerId, kind, cancellationToken))
            .ToToolResult($"Provider {providerId} has no '{kind}' term (or no provider with that id). See admin_list_terms.");
        return $"Deleted term {deleted} of provider {providerId}.";
    }

    private static string ProviderNotFound(int providerId) => $"No provider with id {providerId}. Find ids with admin_list_providers.";
}
