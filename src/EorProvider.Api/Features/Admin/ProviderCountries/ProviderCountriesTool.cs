using System.ComponentModel;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.OutputCaching;
using ModelContextProtocol.Server;

namespace EorProvider.Api.Features.Admin.ProviderCountries;

/// <summary>
/// Admin MCP tools over the countries a provider covers (<c>admin_list_countries</c>, <c>admin_set_country</c>,
/// <c>admin_delete_country</c>), through <see cref="ProviderCountriesHandler"/> like <c>/api/admin/providers/{id}/countries</c>.
/// </summary>
[McpServerToolType]
public static class ProviderCountriesTool
{
    public const string ListName = "admin_list_countries";
    public const string SetName = "admin_set_country";
    public const string DeleteName = "admin_delete_country";

    [McpServerTool(
        Name = ListName, Title = "List provider countries",
        ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("List the countries a provider covers: ISO code, name, coverage (OwnedEntity, Partner or Unknown), legal entity name, source URL and check date.")]
    public static async Task<IReadOnlyList<CountryRow>> ListAsync(
        AppDbContext db,
        [Description("Provider id from admin_list_providers.")] int providerId,
        CancellationToken cancellationToken = default) =>
        (await ProviderCountriesHandler.ListAsync(db, providerId, cancellationToken)).ToToolResult(ProviderNotFound(providerId));

    [McpServerTool(
        Name = SetName, Title = "Set provider country",
        ReadOnly = false, Idempotent = true, Destructive = true, OpenWorld = false, UseStructuredContent = true)]
    [Description(
        "Add or replace one covered country (upsert by country code; a stored fact is fully replaced). Give the coverage type "
        + "the provider states (own entity or partner), the sourceUrl of the page that states it and verifiedOn.")]
    public static async Task<CountryRow> SetAsync(
        AppDbContext db,
        IOutputCacheStore outputCache,
        TimeProvider clock,
        [Description("Provider id from admin_list_providers.")] int providerId,
        [Description("ISO 3166-1 alpha-2 country code, e.g. 'DE'.")] string countryCode,
        [Description("How the provider covers the country.")] CountryInput country,
        CancellationToken cancellationToken = default) =>
        (await ProviderCountriesHandler.UpsertAsync(db, outputCache, clock, providerId, countryCode, country, cancellationToken))
            .ToToolResult(ProviderNotFound(providerId));

    [McpServerTool(
        Name = DeleteName, Title = "Delete provider country",
        ReadOnly = false, Idempotent = true, Destructive = true, OpenWorld = false)]
    [Description("Remove one country from a provider's coverage.")]
    public static async Task<string> DeleteAsync(
        AppDbContext db,
        IOutputCacheStore outputCache,
        TimeProvider clock,
        [Description("Provider id from admin_list_providers.")] int providerId,
        [Description("ISO 3166-1 alpha-2 country code, e.g. 'DE'.")] string countryCode,
        CancellationToken cancellationToken = default)
    {
        var deleted = (await ProviderCountriesHandler.DeleteAsync(db, outputCache, clock, providerId, countryCode, cancellationToken))
            .ToToolResult($"Provider {providerId} has no country '{countryCode}' (or no provider with that id). See admin_list_countries.");
        return $"Deleted country {deleted} of provider {providerId}.";
    }

    private static string ProviderNotFound(int providerId) => $"No provider with id {providerId}. Find ids with admin_list_providers.";
}
