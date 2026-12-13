using System.ComponentModel;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.OutputCaching;
using ModelContextProtocol.Server;

namespace EorProvider.Api.Features.Admin.ProviderPrices;

/// <summary>
/// Admin MCP tools over a provider's prices (<c>admin_list_prices</c>, <c>admin_add_price</c>, <c>admin_update_price</c>,
/// <c>admin_delete_price</c>), through <see cref="ProviderPricesHandler"/> like <c>/api/admin/providers/{id}/prices</c>.
/// </summary>
[McpServerToolType]
public static class ProviderPricesTool
{
    public const string ListName = "admin_list_prices";
    public const string AddName = "admin_add_price";
    public const string UpdateName = "admin_update_price";
    public const string DeleteName = "admin_delete_price";

    [McpServerTool(
        Name = ListName, Title = "List provider prices",
        ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false, UseStructuredContent = true)]
    [Description(
        "List a provider's stored prices with their ids: service, plan, country (null = global \"from\" price), status, amount, "
        + "currency, period, billing, wording as stated, source URL and check date.")]
    public static async Task<IReadOnlyList<PriceRow>> ListAsync(
        AppDbContext db,
        [Description("Provider id from admin_list_providers.")] int providerId,
        CancellationToken cancellationToken = default) =>
        (await ProviderPricesHandler.ListAsync(db, providerId, cancellationToken)).ToToolResult(ProviderNotFound(providerId));

    [McpServerTool(
        Name = AddName, Title = "Add provider price",
        ReadOnly = false, Idempotent = false, Destructive = false, OpenWorld = false, UseStructuredContent = true)]
    [Description(
        "Add one price. Service + country + plan must be new for the provider (else update that price with admin_update_price). "
        + "Give the vendor's wording (asStated), the sourceUrl of the pricing page and verifiedOn. Amounts are minor units "
        + "(59900 = 599.00). Adding a price does not change the provider's \"EOR from\" basePriceUsd: set that with "
        + "admin_update_provider.")]
    public static async Task<PriceRow> AddAsync(
        AppDbContext db,
        IOutputCacheStore outputCache,
        TimeProvider clock,
        [Description("Provider id from admin_list_providers.")] int providerId,
        [Description("The price.")] PriceInput price,
        CancellationToken cancellationToken = default) =>
        (await ProviderPricesHandler.AddAsync(db, outputCache, clock, providerId, price, cancellationToken))
            .ToToolResult(ProviderNotFound(providerId));

    [McpServerTool(
        Name = UpdateName, Title = "Update provider price",
        ReadOnly = false, Idempotent = true, Destructive = true, OpenWorld = false, UseStructuredContent = true)]
    [Description(
        "Replace one stored price (full replace: fields left out become empty). Take the row from admin_list_prices, change "
        + "what the source page says now, and send every field back.")]
    public static async Task<PriceRow> UpdateAsync(
        AppDbContext db,
        IOutputCacheStore outputCache,
        TimeProvider clock,
        [Description("Provider id from admin_list_providers.")] int providerId,
        [Description("Price id from admin_list_prices.")] int priceId,
        [Description("All fields of the price.")] PriceInput price,
        CancellationToken cancellationToken = default) =>
        (await ProviderPricesHandler.UpdateAsync(db, outputCache, clock, providerId, priceId, price, cancellationToken))
            .ToToolResult(PriceNotFound(providerId, priceId));

    [McpServerTool(
        Name = DeleteName, Title = "Delete provider price",
        ReadOnly = false, Idempotent = true, Destructive = true, OpenWorld = false)]
    [Description("Delete one stored price, e.g. a plan the provider no longer publishes.")]
    public static async Task<string> DeleteAsync(
        AppDbContext db,
        IOutputCacheStore outputCache,
        TimeProvider clock,
        [Description("Provider id from admin_list_providers.")] int providerId,
        [Description("Price id from admin_list_prices.")] int priceId,
        CancellationToken cancellationToken = default)
    {
        (await ProviderPricesHandler.DeleteAsync(db, outputCache, clock, providerId, priceId, cancellationToken))
            .ToToolResult(PriceNotFound(providerId, priceId));
        return $"Deleted price {priceId} of provider {providerId}.";
    }

    private static string ProviderNotFound(int providerId) => $"No provider with id {providerId}. Find ids with admin_list_providers.";

    private static string PriceNotFound(int providerId, int priceId) =>
        $"No price {priceId} on provider {providerId}. Find ids with admin_list_providers and admin_list_prices.";
}
