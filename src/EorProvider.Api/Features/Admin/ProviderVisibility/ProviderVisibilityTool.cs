using System.ComponentModel;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.OutputCaching;
using ModelContextProtocol.Server;

namespace EorProvider.Api.Features.Admin.ProviderVisibility;

/// <summary>
/// Admin MCP tool <c>admin_set_provider_visibility</c>: same as <c>PATCH /api/admin/providers/{id}/visibility</c>
/// (<see cref="ProviderVisibilityHandler"/>).
/// </summary>
[McpServerToolType]
public static class ProviderVisibilityTool
{
    public const string Name = "admin_set_provider_visibility";

    [McpServerTool(
        Name = Name, Title = "Show or hide provider",
        ReadOnly = false, Idempotent = true, Destructive = false, OpenWorld = false, UseStructuredContent = true)]
    [Description(
        "Show or hide a provider. Hidden providers and their facts disappear from every public page, API, MCP tool and SEO "
        + "file (their page answers 404) but keep all data; showing them again restores everything.")]
    public static async Task<ProviderVisibilityResult> SetAsync(
        AppDbContext db,
        IOutputCacheStore outputCache,
        TimeProvider clock,
        [Description("Provider id from admin_list_providers.")] int providerId,
        [Description("true = listed publicly; false = hidden everywhere public.")] bool isVisible,
        CancellationToken cancellationToken = default) =>
        (await ProviderVisibilityHandler.SetAsync(
            db, outputCache, clock, providerId, new VisibilityInput { IsVisible = isVisible }, cancellationToken))
            .ToToolResult($"No provider with id {providerId}. Find ids with admin_list_providers.");
}
