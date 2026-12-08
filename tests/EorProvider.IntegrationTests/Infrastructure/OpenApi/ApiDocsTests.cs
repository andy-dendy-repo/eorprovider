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

    [Theory]
    [InlineData("/api/providers")]
    [InlineData("/api/import/items")]
    public async Task OpenApiDocument_Paths_ContainEndpoint(string path)
    {
        using var document = await GetDocumentAsync();

        document.RootElement.GetProperty("paths").TryGetProperty(path, out _).ShouldBeTrue();
    }

    [Fact]
    public async Task OpenApiDocument_SecuritySchemes_DescribeImportKeyHeader()
    {
        using var document = await GetDocumentAsync();

        var scheme = document.RootElement.GetProperty("components").GetProperty("securitySchemes").GetProperty("ImportKey");
        scheme.GetProperty("type").GetString().ShouldBe("apiKey");
        scheme.GetProperty("in").GetString().ShouldBe("header");
        scheme.GetProperty("name").GetString().ShouldBe("X-Import-Key");
    }

    [Fact]
    public async Task OpenApiDocument_ImportOperation_RequiresImportKey()
    {
        using var document = await GetDocumentAsync();

        var security = ImportOperation(document).GetProperty("security");
        security.EnumerateArray().Any(requirement => requirement.TryGetProperty("ImportKey", out _)).ShouldBeTrue();
    }

    [Fact]
    public async Task OpenApiDocument_ImportOperation_HasJsonRequestBody()
    {
        using var document = await GetDocumentAsync();

        ImportOperation(document).GetProperty("requestBody").GetProperty("content")
            .TryGetProperty("application/json", out _).ShouldBeTrue();
    }

    [Theory]
    [InlineData("401")]
    [InlineData("404")]
    public async Task OpenApiDocument_ImportOperation_DocumentsResponse(string status)
    {
        using var document = await GetDocumentAsync();

        ImportOperation(document).GetProperty("responses").TryGetProperty(status, out _).ShouldBeTrue();
    }

    [Fact]
    public async Task SwaggerUi_Get_ReturnsHtml()
    {
        var response = await factory.CreateClient().GetAsync(
            new Uri("/swagger/index.html", UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("text/html");
    }

    private async Task<JsonDocument> GetDocumentAsync()
    {
        var json = await factory.CreateClient().GetStringAsync(
            new Uri("/openapi/v1.json", UriKind.Relative), TestContext.Current.CancellationToken);
        return JsonDocument.Parse(json);
    }

    private static JsonElement ImportOperation(JsonDocument document) =>
        document.RootElement.GetProperty("paths").GetProperty("/api/import/items").GetProperty("put");
}
