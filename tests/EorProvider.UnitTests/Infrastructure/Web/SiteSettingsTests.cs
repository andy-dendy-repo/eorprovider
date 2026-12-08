using EorProvider.Api.Infrastructure.Web;

namespace EorProvider.UnitTests.Infrastructure.Web;

public sealed class SiteSettingsTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void BaseUrl_NotConfigured_UsesDefault(string? baseUrl) =>
        new SiteSettings(baseUrl).BaseUrl.ShouldBe("https://eorprovider.com");

    [Fact]
    public void BaseUrl_TrailingSlashAndSpaces_AreTrimmed() =>
        new SiteSettings(" https://staging.example/ ").BaseUrl.ShouldBe("https://staging.example");

    [Theory]
    [InlineData("/providers/deel")]
    [InlineData("providers/deel")]
    public void Absolute_Path_JoinsWithSingleSlash(string path) =>
        new SiteSettings("https://eorprovider.com/").Absolute(path).ShouldBe("https://eorprovider.com/providers/deel");

    [Fact]
    public void Absolute_Root_EndsWithSlash() =>
        new SiteSettings(null).Absolute("/").ShouldBe("https://eorprovider.com/");
}
