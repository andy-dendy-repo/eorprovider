using System.ComponentModel;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.OutputCaching;
using ModelContextProtocol.Server;

namespace EorProvider.Api.Features.Admin.ProviderServices;

/// <summary>
/// Admin MCP tools <c>admin_get_services</c> and <c>admin_set_services</c>: same as <c>GET</c>/<c>PUT
/// /api/admin/providers/{id}/services</c> (<see cref="ProviderServicesHandler"/>).
/// </summary>
[McpServerToolType]
public static class ProviderServicesTool
{
    public const string GetName = "admin_get_services";
    public const string SetName = "admin_set_services";

    /// <summary>The seeded service slugs (<see cref="ServiceSeed"/>), in display order.</summary>
    public const string ServiceSlugs =
        "employer-of-record, contractor-of-record, contractor-management, global-payroll, peo, visa-immigration, "
        + "benefits-administration, background-checks, equipment, relocation, hris, compliance";

    [McpServerTool(
        Name = GetName, Title = "Get provider services",
        ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("Get the service slugs a provider offers, in display order.")]
    public static async Task<ProviderServiceList> GetAsync(
        AppDbContext db,
        [Description("Provider id from admin_list_providers.")] int providerId,
        CancellationToken cancellationToken = default) =>
        (await ProviderServicesHandler.GetAsync(db, providerId, cancellationToken)).ToToolResult(NotFound(providerId));

    [McpServerTool(
        Name = SetName, Title = "Set provider services",
        ReadOnly = false, Idempotent = true, Destructive = true, OpenWorld = false, UseStructuredContent = true)]
    [Description(
        "Replace the whole set of services a provider offers: services not in the list are removed. Read admin_get_services "
        + "first and send the full list. Valid slugs: " + ServiceSlugs + ".")]
    public static async Task<ProviderServiceList> SetAsync(
        AppDbContext db,
        IOutputCacheStore outputCache,
        TimeProvider clock,
        [Description("Provider id from admin_list_providers.")] int providerId,
        [Description("Every service the provider offers, as slugs, e.g. [\"employer-of-record\", \"global-payroll\"]; [] removes all.")]
        string[] services,
        CancellationToken cancellationToken = default) =>
        (await ProviderServicesHandler.SetAsync(
            db, outputCache, clock, providerId, new ServicesInput { Services = services?.ToList() }, cancellationToken))
            .ToToolResult(NotFound(providerId));

    private static string NotFound(int providerId) => $"No provider with id {providerId}. Find ids with admin_list_providers.";
}
