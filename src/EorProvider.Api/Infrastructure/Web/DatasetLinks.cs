namespace EorProvider.Api.Infrastructure.Web;

/// <summary>
/// Public mirrors of the open dataset (config <c>Dataset:GitHubUrl</c>, <c>Dataset:HuggingFaceUrl</c>). A value that is not an
/// absolute http(s) URL is treated as missing, so the page and JSON-LD leave it out.
/// </summary>
public sealed class DatasetLinks
{
    public DatasetLinks(string? gitHubUrl, string? huggingFaceUrl)
    {
        GitHubUrl = Display.HttpUrl(gitHubUrl?.Trim());
        HuggingFaceUrl = Display.HttpUrl(huggingFaceUrl?.Trim());
    }

    public string? GitHubUrl { get; }

    public string? HuggingFaceUrl { get; }

    /// <summary>The configured mirror URLs, GitHub first (schema.org <c>sameAs</c>).</summary>
    public IReadOnlyList<string> All => new[] { GitHubUrl, HuggingFaceUrl }.OfType<string>().ToList();
}
