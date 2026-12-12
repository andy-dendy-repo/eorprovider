using System.ComponentModel;
using EorProvider.Api.Infrastructure.Database;
using ModelContextProtocol.Server;

namespace EorProvider.Api.Features.Admin.ListProviders;

/// <summary>Admin MCP tool <c>admin_list_providers</c>: same as <c>GET /api/admin/providers</c> (<see cref="AdminListProvidersHandler"/>).</summary>
[McpServerToolType]
public static class AdminListProvidersTool
{
    public const string Name = "admin_list_providers";

    [McpServerTool(
        Name = Name, Title = "List providers (admin)",
        ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false, UseStructuredContent = true)]
    [Description(
        "List every provider, hidden ones included, 50 per page in the public list order, with id, name, slug, website, "
        + "\"EOR from\" price, countries covered, sort order, visibility and last update. Use it to find a provider's id "
        + "(every other admin tool takes providerId) and to check whether a provider already exists before creating it.")]
    public static Task<AdminProviderList> ListAsync(
        AppDbContext db,
        [Description("Case-insensitive substring of the name or slug, e.g. 'deel'; empty = all providers.")] string? search = null,
        [Description("Page number, from 1 (clamped to the last page).")] int? page = null,
        CancellationToken cancellationToken = default) =>
        AdminListProvidersHandler.ListAsync(db, search, page ?? 1, cancellationToken);
}
