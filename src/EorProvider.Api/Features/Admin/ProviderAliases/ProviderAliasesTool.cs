using System.ComponentModel;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.OutputCaching;
using ModelContextProtocol.Server;

namespace EorProvider.Api.Features.Admin.ProviderAliases;

/// <summary>
/// Admin MCP tools over a provider's aliases (<c>admin_list_aliases</c>, <c>admin_add_alias</c>, <c>admin_delete_alias</c>),
/// through <see cref="ProviderAliasesHandler"/> like <c>/api/admin/providers/{id}/aliases</c>.
/// </summary>
[McpServerToolType]
public static class ProviderAliasesTool
{
    public const string ListName = "admin_list_aliases";
    public const string AddName = "admin_add_alias";
    public const string DeleteName = "admin_delete_alias";

    [McpServerTool(
        Name = ListName, Title = "List provider aliases",
        ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("List a provider's aliases (other spellings of its name, stored lower-case) with their ids.")]
    public static async Task<IReadOnlyList<AliasRow>> ListAsync(
        AppDbContext db,
        [Description("Provider id from admin_list_providers.")] int providerId,
        CancellationToken cancellationToken = default) =>
        (await ProviderAliasesHandler.ListAsync(db, providerId, cancellationToken)).ToToolResult(ProviderNotFound(providerId));

    [McpServerTool(
        Name = AddName, Title = "Add provider alias",
        ReadOnly = false, Idempotent = false, Destructive = false, OpenWorld = false, UseStructuredContent = true)]
    [Description(
        "Add another name the provider is known by (former name, brand or common spelling), so search finds it. Aliases are "
        + "unique across providers.")]
    public static async Task<AliasRow> AddAsync(
        AppDbContext db,
        IOutputCacheStore outputCache,
        TimeProvider clock,
        [Description("Provider id from admin_list_providers.")] int providerId,
        [Description("The alias, e.g. 'Remote Technology'.")] string alias,
        CancellationToken cancellationToken = default) =>
        (await ProviderAliasesHandler.AddAsync(db, outputCache, clock, providerId, new AliasInput { Alias = alias }, cancellationToken))
            .ToToolResult(ProviderNotFound(providerId));

    [McpServerTool(
        Name = DeleteName, Title = "Delete provider alias",
        ReadOnly = false, Idempotent = true, Destructive = true, OpenWorld = false)]
    [Description("Delete one alias of a provider.")]
    public static async Task<string> DeleteAsync(
        AppDbContext db,
        IOutputCacheStore outputCache,
        TimeProvider clock,
        [Description("Provider id from admin_list_providers.")] int providerId,
        [Description("Alias id from admin_list_aliases.")] int aliasId,
        CancellationToken cancellationToken = default)
    {
        (await ProviderAliasesHandler.DeleteAsync(db, outputCache, clock, providerId, aliasId, cancellationToken))
            .ToToolResult($"No alias {aliasId} on provider {providerId}. See admin_list_aliases.");
        return $"Deleted alias {aliasId} of provider {providerId}.";
    }

    private static string ProviderNotFound(int providerId) => $"No provider with id {providerId}. Find ids with admin_list_providers.";
}
