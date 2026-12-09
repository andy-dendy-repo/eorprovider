using EorProvider.Api.Features.Seo.ServerCard;
using EorProvider.Api.Infrastructure.Web;

namespace EorProvider.UnitTests.Features.Seo;

public sealed class ServerCardEndpointTests
{
    private static readonly SiteSettings Site = new("https://eorprovider.com");

    [Fact]
    public void Build_Always_HasSchemaNameTitleDescriptionAndVersion()
    {
        var card = ServerCardEndpoint.Build(Site);

        card.Schema.ShouldBe("https://static.modelcontextprotocol.io/schemas/v1/server-card.schema.json");
        card.Name.ShouldBe("com.eorprovider/directory");
        card.Title.ShouldBe("EOR Provider");
        card.Description.ShouldBe(McpSetup.Description);
        card.Version.ShouldBe(McpSetup.Version);
    }

    [Fact]
    public void Build_Always_WebsiteIsDevelopersPage() =>
        ServerCardEndpoint.Build(Site).WebsiteUrl.ShouldBe("https://eorprovider.com/developers");

    [Fact]
    public void Build_Always_HasOneStreamableHttpRemoteAtMcpUrl()
    {
        var remote = ServerCardEndpoint.Build(Site).Remotes.ShouldHaveSingleItem();

        remote.Type.ShouldBe("streamable-http");
        remote.Url.ShouldBe("https://eorprovider.com/mcp");
        remote.SupportedProtocolVersions.ShouldBe(McpSetup.ProtocolVersions);
    }

    [Fact]
    public void Build_OtherBaseUrl_UrlsFollowBaseUrl()
    {
        var card = ServerCardEndpoint.Build(new SiteSettings("https://staging.example.org/"));

        card.WebsiteUrl.ShouldBe("https://staging.example.org/developers");
        card.Remotes.ShouldHaveSingleItem().Url.ShouldBe("https://staging.example.org/mcp");
    }

    [Fact]
    public void Path_Always_IsUnderMcpPath() =>
        ServerCardEndpoint.Path.ShouldBe("/mcp/server-card");
}
