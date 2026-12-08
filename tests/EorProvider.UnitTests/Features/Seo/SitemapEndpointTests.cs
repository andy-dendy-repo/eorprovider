using System.Xml.Linq;
using EorProvider.Api.Features.Seo.Sitemap;
using EorProvider.Api.Infrastructure.Web;

namespace EorProvider.UnitTests.Features.Seo;

public sealed class SitemapEndpointTests
{
    private static readonly XNamespace Ns = "http://www.sitemaps.org/schemas/sitemap/0.9";
    private static readonly SiteSettings Site = new("https://eorprovider.com");

    private static XDocument Parse(params SitemapUrl[] urls) => XDocument.Parse(SitemapEndpoint.Build(Site, urls));

    [Fact]
    public void Build_Urls_StartsWithUtf8XmlDeclaration() =>
        SitemapEndpoint.Build(Site, [new SitemapUrl("/", null)]).ShouldStartWith("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");

    [Fact]
    public void Build_Urls_IsUrlsetInSitemapNamespace() =>
        Parse(new SitemapUrl("/", null)).Root.ShouldNotBeNull().Name.ShouldBe(Ns + "urlset");

    [Fact]
    public void Build_Paths_BecomeAbsoluteLocsInOrder() =>
        Parse(new SitemapUrl("/", null), new SitemapUrl("/providers/deel", null))
            .Descendants(Ns + "loc").Select(l => l.Value)
            .ShouldBe(["https://eorprovider.com/", "https://eorprovider.com/providers/deel"]);

    [Fact]
    public void Build_LastModified_IsIsoDate() =>
        Parse(new SitemapUrl("/providers/deel", new DateOnly(2026, 1, 5)))
            .Descendants(Ns + "lastmod").ShouldHaveSingleItem().Value.ShouldBe("2026-01-05");

    [Fact]
    public void Build_NoLastModified_OmitsLastmod() =>
        Parse(new SitemapUrl("/about", null)).Descendants(Ns + "lastmod").ShouldBeEmpty();

    [Fact]
    public void Build_NoUrls_IsEmptyUrlset() =>
        Parse().Root.ShouldNotBeNull().Elements().ShouldBeEmpty();
}
