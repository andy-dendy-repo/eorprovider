using EorProvider.Api.Features.Seo.Robots;

namespace EorProvider.UnitTests.Features.Seo;

public sealed class RobotsEndpointTests
{
    private static string[] Lines() => RobotsEndpoint.Content("https://eorprovider.com").Split('\n');

    [Fact]
    public void Content_BaseUrl_PointsToSitemap() =>
        Lines().ShouldContain("Sitemap: https://eorprovider.com/sitemap.xml");

    [Fact]
    public void Content_BaseUrl_NamesHostInFirstComment() =>
        Lines()[0].ShouldStartWith("# eorprovider.com ");

    [Fact]
    public void Content_Always_AllowsEveryoneAndBlocksOnlySwagger()
    {
        var lines = Lines();

        lines.ShouldContain("User-agent: *");
        lines.Where(l => l.StartsWith("Disallow:", StringComparison.Ordinal)).Distinct().ShouldBe(["Disallow: /swagger/"]);
    }

    [Theory]
    [InlineData("GPTBot")]
    [InlineData("OAI-SearchBot")]
    [InlineData("ClaudeBot")]
    [InlineData("PerplexityBot")]
    [InlineData("Google-Extended")]
    public void Content_AiCrawler_IsNamed(string agent) =>
        Lines().ShouldContain($"User-agent: {agent}");

    [Fact]
    public void Content_Always_HasNoIndentedLines() =>
        Lines().ShouldAllBe(l => l.Length == 0 || !char.IsWhiteSpace(l[0]));
}
