namespace EorProvider.Api.Infrastructure.Web;

/// <summary>Output cache names shared by the pages, the SEO endpoints and the import (which evicts them).</summary>
public static class SiteCache
{
    /// <summary>Policy for public pages and SEO files: 10 minutes, varies by query, tagged <see cref="ProvidersTag"/>.</summary>
    public const string PagesPolicy = "pages";

    /// <summary>Tag on every cached response built from provider data; evicted after each import.</summary>
    public const string ProvidersTag = "providers";
}
