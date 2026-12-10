using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.OutputCaching;

namespace EorProvider.Api.Features.Admin.ProviderVisibility;

/// <summary>
/// Shows or hides a provider (<c>Provider.IsVisible</c>). Hidden providers and their facts disappear from every public
/// listing, page, API, MCP tool and SEO file; the admin and the import still see them. Sets <c>UpdatedAt</c> and evicts the
/// public pages.
/// </summary>
public static class ProviderVisibilityHandler
{
    public static async Task<AdminResult<ProviderVisibilityResult>> SetAsync(
        AppDbContext db,
        IOutputCacheStore outputCache,
        TimeProvider clock,
        int id,
        VisibilityInput? input,
        CancellationToken cancellationToken)
    {
        var provider = await AdminWrites.FindProviderAsync(db, id, cancellationToken);
        if (provider is null)
        {
            return AdminResult.NotFound<ProviderVisibilityResult>();
        }

        if (input?.IsVisible is not { } isVisible)
        {
            return AdminResult.Invalid<ProviderVisibilityResult>("isVisible", "Required: true or false.");
        }

        provider.IsVisible = isVisible;
        await AdminWrites.SaveAsync(db, provider, outputCache, clock, cancellationToken);
        return AdminResult.Ok(new ProviderVisibilityResult(provider.Id, provider.Slug, provider.IsVisible));
    }
}
