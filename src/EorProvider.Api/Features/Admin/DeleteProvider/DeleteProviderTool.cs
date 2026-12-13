using System.ComponentModel;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.OutputCaching;
using ModelContextProtocol.Server;

namespace EorProvider.Api.Features.Admin.DeleteProvider;

/// <summary>Admin MCP tool <c>admin_delete_provider</c>: same as <c>DELETE /api/admin/providers/{id}</c> (<see cref="DeleteProviderHandler"/>).</summary>
[McpServerToolType]
public static class DeleteProviderTool
{
    public const string Name = "admin_delete_provider";

    [McpServerTool(
        Name = Name, Title = "Delete provider permanently",
        ReadOnly = false, Idempotent = true, Destructive = true, OpenWorld = false, UseStructuredContent = true)]
    [Description(
        "Permanently delete a provider with all its prices, countries, terms, ratings, aliases and services. Cannot be undone. "
        + "Only when the user explicitly asks to delete it; to take a provider off the site use admin_set_provider_visibility "
        + "with isVisible false instead.")]
    public static async Task<DeletedProvider> DeleteAsync(
        AppDbContext db,
        IOutputCacheStore outputCache,
        [Description("Provider id from admin_list_providers.")] int providerId,
        CancellationToken cancellationToken = default) =>
        (await DeleteProviderHandler.DeleteAsync(db, outputCache, providerId, cancellationToken))
            .ToToolResult($"No provider with id {providerId}. Find ids with admin_list_providers.");
}
