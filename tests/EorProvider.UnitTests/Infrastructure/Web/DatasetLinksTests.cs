using EorProvider.Api.Infrastructure.Web;

namespace EorProvider.UnitTests.Infrastructure.Web;

public sealed class DatasetLinksTests
{
    [Fact]
    public void All_BothConfigured_GitHubFirst() =>
        new DatasetLinks(" https://github.com/o/r ", "https://huggingface.co/datasets/o/r").All
            .ShouldBe(["https://github.com/o/r", "https://huggingface.co/datasets/o/r"]);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("github.com/o/r")]
    [InlineData("javascript:alert(1)")]
    public void Url_MissingOrNotHttp_IsNull(string? url)
    {
        var links = new DatasetLinks(url, url);

        links.GitHubUrl.ShouldBeNull();
        links.HuggingFaceUrl.ShouldBeNull();
        links.All.ShouldBeEmpty();
    }
}
