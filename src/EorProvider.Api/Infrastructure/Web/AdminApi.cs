namespace EorProvider.Api.Infrastructure.Web;

/// <summary>
/// The admin API: every route under <c>/api/admin</c>, guarded by the access key (<see cref="ImportKeyFilter"/>), documented
/// only in the admin OpenAPI document (group <see cref="GroupName"/>), never output-cached or rate limited, <c>no-store</c>.
/// Each admin slice maps its own small endpoints on <see cref="MapAdminProviders"/>.
/// </summary>
public static class AdminApi
{
    /// <summary>OpenAPI document and endpoint group name of the admin API (and the import endpoint).</summary>
    public const string GroupName = "admin";

    /// <summary>Route prefix of the provider resources.</summary>
    public const string ProvidersPrefix = "/api/admin/providers";

    /// <summary>A route group at <see cref="ProvidersPrefix"/> with the key guard and the admin document group name.</summary>
    public static RouteGroupBuilder MapAdminProviders(this IEndpointRouteBuilder app, string tag)
    {
        ArgumentNullException.ThrowIfNull(app);
        return app.MapGroup(ProvidersPrefix)
            .RequireImportKey()
            .WithGroupName(GroupName)
            .WithTags(tag);
    }

    /// <summary>URL of one provider resource, e.g. <c>ProviderUrl(5, "prices/9")</c> → <c>/api/admin/providers/5/prices/9</c>.</summary>
    public static string ProviderUrl(int providerId, string relative = "") =>
        relative.Length == 0 ? $"{ProvidersPrefix}/{providerId}" : $"{ProvidersPrefix}/{providerId}/{relative}";
}
