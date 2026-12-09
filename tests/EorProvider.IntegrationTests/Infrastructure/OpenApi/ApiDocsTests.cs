using System.Net;
using System.Text.Json;

namespace EorProvider.IntegrationTests.Infrastructure.OpenApi;

public sealed class ApiDocsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task OpenApiDocument_Get_ReturnsJson()
    {
        var response = await factory.CreateClient().GetAsync(
            new Uri("/openapi/v1.json", UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/json");
    }

    [Fact]
    public async Task OpenApiDocument_Paths_AreOnlyThePublicApi()
    {
        using var document = await GetDocumentAsync();

        document.RootElement.GetProperty("paths").EnumerateObject().Select(p => p.Name)
            .ShouldBe(["/api/providers", "/api/providers/{slug}"], ignoreOrder: true);
    }

    [Fact]
    public async Task OpenApiDocument_Paths_HaveOnlyGetOperations()
    {
        using var document = await GetDocumentAsync();

        document.RootElement.GetProperty("paths").EnumerateObject()
            .SelectMany(path => path.Value.EnumerateObject().Select(operation => operation.Name))
            .Where(name => name != "parameters")
            .ShouldAllBe(name => name == "get");
    }

    [Theory]
    [InlineData("/api/import")]
    [InlineData("/api/admin")]
    [InlineData("X-Import-Key")]
    [InlineData("ImportKey")]
    public async Task OpenApiDocument_Text_NeverMentionsImportOrAdmin(string text)
    {
        var json = await factory.CreateClient().GetStringAsync(
            new Uri("/openapi/v1.json", UriKind.Relative), TestContext.Current.CancellationToken);

        json.ShouldNotContain(text);
    }

    [Fact]
    public async Task OpenApiDocument_HasNoSecuritySchemes()
    {
        using var document = await GetDocumentAsync();

        var hasSchemes = document.RootElement.TryGetProperty("components", out var components)
            && components.TryGetProperty("securitySchemes", out _);
        hasSchemes.ShouldBeFalse();
    }

    [Fact]
    public async Task SwaggerUi_Get_ReturnsHtml()
    {
        var response = await factory.CreateClient().GetAsync(
            new Uri("/swagger/index.html", UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("text/html");
    }

    [Fact]
    public async Task SwaggerUi_Config_ListsOnlyPublicDocument()
    {
        // Swashbuckle serves the UI config (ConfigObject with the document URLs) from index.js, not index.html.
        var script = await factory.CreateClient().GetStringAsync(
            new Uri("/swagger/index.js", UriKind.Relative), TestContext.Current.CancellationToken);

        script.ShouldContain("/openapi/v1.json", Case.Sensitive);
        script.ShouldNotContain("admin");
    }

    [Fact]
    public async Task AdminDocument_PublicOpenApiUrl_Returns404()
    {
        var response = await factory.CreateClient().GetAsync(
            new Uri("/openapi/admin.json", UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private async Task<JsonDocument> GetDocumentAsync()
    {
        var json = await factory.CreateClient().GetStringAsync(
            new Uri("/openapi/v1.json", UriKind.Relative), TestContext.Current.CancellationToken);
        return JsonDocument.Parse(json);
    }
}
