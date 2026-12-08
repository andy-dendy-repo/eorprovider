namespace EorProvider.Api.Infrastructure.Web;

/// <summary>Site-wide constants and the public base URL (config <c>Site:BaseUrl</c>) used for canonical, Open Graph, sitemap and JSON-LD URLs.</summary>
public sealed class SiteSettings
{
    public const string SiteName = "EOR Provider";
    public const string ContactEmail = "andrii.myronov@proton.me";
    public const string DefaultBaseUrl = "https://eorprovider.com";

    public SiteSettings(string? baseUrl) =>
        BaseUrl = (string.IsNullOrWhiteSpace(baseUrl) ? DefaultBaseUrl : baseUrl.Trim()).TrimEnd('/');

    /// <summary>Absolute base URL without a trailing slash, e.g. <c>https://eorprovider.com</c>.</summary>
    public string BaseUrl { get; }

    /// <summary>Absolute URL for a site path, e.g. <c>/providers/deel</c> → <c>https://eorprovider.com/providers/deel</c>.</summary>
    public string Absolute(string path) =>
        BaseUrl + (path.StartsWith('/') ? path : "/" + path);
}
