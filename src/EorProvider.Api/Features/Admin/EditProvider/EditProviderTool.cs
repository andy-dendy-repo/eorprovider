using System.ComponentModel;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.OutputCaching;
using ModelContextProtocol.Server;

namespace EorProvider.Api.Features.Admin.EditProvider;

/// <summary>
/// Admin MCP tools over a provider's core fields: <c>admin_get_provider</c>, <c>admin_create_provider</c> and
/// <c>admin_update_provider</c>, through <see cref="EditProviderHandler"/> (same rules as the admin API and the Core tab).
/// </summary>
[McpServerToolType]
public static class EditProviderTool
{
    public const string GetName = "admin_get_provider";
    public const string CreateName = "admin_create_provider";
    public const string UpdateName = "admin_update_provider";

    [McpServerTool(
        Name = GetName, Title = "Get provider core fields",
        ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false, UseStructuredContent = true)]
    [Description(
        "Get a provider's core fields as stored (hidden providers too): name, slug, website, description, \"EOR from\" price, "
        + "countries covered, founded year, headquarters country, entity model, owned entities, sort order, visibility. "
        + "Read this before admin_update_provider and send the whole record back.")]
    public static async Task<ProviderCore> GetAsync(
        AppDbContext db,
        [Description("Provider id from admin_list_providers.")] int providerId,
        CancellationToken cancellationToken = default) =>
        (await EditProviderHandler.GetAsync(db, providerId, cancellationToken)).ToToolResult(NotFound(providerId));

    [McpServerTool(
        Name = CreateName, Title = "Create provider",
        ReadOnly = false, Idempotent = false, Destructive = false, OpenWorld = false, UseStructuredContent = true)]
    [Description(
        "Create a provider from its core fields (name, slug and website are enough to start; it is public at once at "
        + "/providers/{slug}). Check with admin_list_providers that it does not exist yet. Returns the stored record with its id; "
        + "then add services, prices, countries, terms, ratings and aliases with their own tools.")]
    public static async Task<ProviderCore> CreateAsync(
        AppDbContext db,
        IOutputCacheStore outputCache,
        TimeProvider clock,
        [Description("The provider's core fields.")] ProviderInput provider,
        CancellationToken cancellationToken = default) =>
        (await EditProviderHandler.CreateAsync(db, outputCache, clock, provider, cancellationToken))
            .ToToolResult("Not found.");

    [McpServerTool(
        Name = UpdateName, Title = "Update provider core fields",
        ReadOnly = false, Idempotent = true, Destructive = true, OpenWorld = false, UseStructuredContent = true)]
    [Description(
        "Replace a provider's core fields. This is a FULL REPLACE: every field you leave out becomes null (description, price, "
        + "sort order, ...). Call admin_get_provider first, change only what you mean to, and send the whole record back. "
        + "Services, prices, countries, terms, ratings, aliases and visibility are not touched (they have their own tools).")]
    public static async Task<ProviderCore> UpdateAsync(
        AppDbContext db,
        IOutputCacheStore outputCache,
        TimeProvider clock,
        [Description("Provider id from admin_list_providers.")] int providerId,
        [Description("All core fields of the provider (the record from admin_get_provider with your changes).")] ProviderInput provider,
        CancellationToken cancellationToken = default) =>
        (await EditProviderHandler.UpdateAsync(db, outputCache, clock, providerId, provider, cancellationToken))
            .ToToolResult(NotFound(providerId));

    private static string NotFound(int providerId) => $"No provider with id {providerId}. Find ids with admin_list_providers.";
}
