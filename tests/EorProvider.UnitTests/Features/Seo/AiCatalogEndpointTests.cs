using EorProvider.Api.Features.Seo.AiCatalog;
using EorProvider.Api.Infrastructure.Web;

namespace EorProvider.UnitTests.Features.Seo;

public sealed class AiCatalogEndpointTests
{
    [Fact]
    public void Build_Always_HasSpecVersion() =>
        AiCatalogEndpoint.Build(new SiteSettings("https://eorprovider.com")).SpecVersion.ShouldBe("1.0");

    [Fact]
    public void Build_Always_HasOneEntryPointingToServerCard()
    {
        var entry = AiCatalogEndpoint.Build(new SiteSettings("https://eorprovider.com")).Entries.ShouldHaveSingleItem();

        entry.Identifier.ShouldBe("urn:air:eorprovider.com:mcp:directory");
        entry.Type.ShouldBe("application/mcp-server-card+json");
        entry.Url.ShouldBe("https://eorprovider.com/mcp/server-card");
    }

    [Fact]
    public void Build_OtherBaseUrl_IdentifierUsesHostAndUrlFollowsBaseUrl()
    {
        var entry = AiCatalogEndpoint.Build(new SiteSettings("https://staging.example.org:8443/")).Entries.ShouldHaveSingleItem();

        entry.Identifier.ShouldBe("urn:air:staging.example.org:mcp:directory");
        entry.Url.ShouldBe("https://staging.example.org:8443/mcp/server-card");
    }
}
