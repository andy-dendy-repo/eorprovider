using System.Net;
using System.Text.Json;
using EorProvider.IntegrationTests.Features.Admin;

namespace EorProvider.IntegrationTests.Infrastructure.OpenApi;

/// <summary>
/// The two OpenAPI documents: public <c>/openapi/v1.json</c> (+ <c>/swagger</c>) has no admin or import operations and no key;
/// the admin document (<c>/api/admin/openapi.json</c> with the key) has the admin API, the import and the <c>X-Import-Key</c> scheme.
/// </summary>
public sealed class ApiDocsTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new() { ImportApiKey = AdminClient.Key };

    public ValueTask InitializeAsync()
    {
        _ = _factory.Server;
        return ValueTask.CompletedTask;
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    // ---- public document ----

    [Fact]
    public async Task OpenApiDocument_Get_ReturnsJson()
    {
        var response = await _factory.CreateClient().GetAsync(new Uri("/openapi/v1.json", UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/json");
    }

    [Fact]
    public async Task OpenApiDocument_Paths_ContainPublicApi()
    {
        using var document = await PublicDocumentAsync();

        document.RootElement.GetProperty("paths").TryGetProperty("/api/providers", out _).ShouldBeTrue();
    }

    [Fact]
    public async Task OpenApiDocument_Paths_HaveNoAdminOrImportOperations()
    {
        using var document = await PublicDocumentAsync();

        Paths(document).ShouldNotBeEmpty();
        Paths(document).ShouldAllBe(path => !path.StartsWith("/api/admin", StringComparison.Ordinal) && !path.StartsWith("/api/import", StringComparison.Ordinal));
    }

    [Fact]
    public async Task OpenApiDocument_DoesNotMentionImportKey()
    {
        var json = await _factory.CreateClient().GetStringAsync(new Uri("/openapi/v1.json", UriKind.Relative), TestContext.Current.CancellationToken);

        json.ShouldNotContain("X-Import-Key");
        json.ShouldNotContain("ImportKey", Case.Sensitive);
    }

    [Fact]
    public async Task OpenApiDocument_DoesNotMentionSortOrder()
    {
        var json = await _factory.CreateClient().GetStringAsync(new Uri("/openapi/v1.json", UriKind.Relative), TestContext.Current.CancellationToken);

        json.ShouldNotContain("sortOrder", Case.Insensitive);
    }

    [Fact]
    public async Task OpenApiDocument_ListProviders_HasNoSortParameter()
    {
        using var document = await PublicDocumentAsync();

        var parameters = document.RootElement.GetProperty("paths").GetProperty("/api/providers").GetProperty("get").GetProperty("parameters")
            .EnumerateArray().Select(p => p.GetProperty("name").GetString()).ToList();
        parameters.ShouldContain("page");
        parameters.ShouldNotContain("sort");
    }

    [Theory]
    [InlineData("/openapi/admin.json")]
    [InlineData("/openapi/v2.json")]
    public async Task OpenApiDocument_OtherNamesUnderPublicPattern_Return404(string url) =>
        (await new AdminApiClient(_factory).Http.GetAsync(new Uri(url, UriKind.Relative), TestContext.Current.CancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);

    [Fact]
    public async Task SwaggerUi_Get_ReturnsHtml()
    {
        var response = await _factory.CreateClient().GetAsync(new Uri("/swagger/index.html", UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("text/html");
    }

    // ---- admin document ----

    [Fact]
    public async Task AdminDocument_WithKey_ReturnsJsonNoStore()
    {
        var response = await new AdminApiClient(_factory).Http.GetAsync(new Uri("/api/admin/openapi.json", UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/json");
        response.Headers.CacheControl?.NoStore.ShouldBe(true);
    }

    [Theory]
    [InlineData("/api/import/items")]
    [InlineData("/api/admin/providers")]
    [InlineData("/api/admin/providers/{id}")]
    [InlineData("/api/admin/providers/{id}/visibility")]
    [InlineData("/api/admin/providers/{id}/services")]
    [InlineData("/api/admin/providers/{id}/prices/{priceId}")]
    [InlineData("/api/admin/providers/{id}/countries/{code}")]
    [InlineData("/api/admin/providers/{id}/terms/{kind}")]
    [InlineData("/api/admin/providers/{id}/ratings/{platform}")]
    [InlineData("/api/admin/providers/{id}/aliases/{aliasId}")]
    public async Task AdminDocument_Paths_ContainEndpoint(string path)
    {
        using var document = await AdminDocumentAsync();

        Paths(document).ShouldContain(path);
    }

    [Fact]
    public async Task AdminDocument_Paths_AreOnlyAdminAndImport()
    {
        using var document = await AdminDocumentAsync();

        Paths(document).ShouldAllBe(path => path.StartsWith("/api/admin/providers", StringComparison.Ordinal) || path == "/api/import/items");
    }

    [Fact]
    public async Task AdminDocument_SecuritySchemes_DescribeImportKeyHeader()
    {
        using var document = await AdminDocumentAsync();

        var scheme = document.RootElement.GetProperty("components").GetProperty("securitySchemes").GetProperty("ImportKey");
        scheme.GetProperty("type").GetString().ShouldBe("apiKey");
        scheme.GetProperty("in").GetString().ShouldBe("header");
        scheme.GetProperty("name").GetString().ShouldBe("X-Import-Key");
    }

    [Fact]
    public async Task AdminDocument_EveryOperation_RequiresImportKeyAndDocuments401()
    {
        using var document = await AdminDocumentAsync();

        var operations = Operations(document).ToList();
        operations.Count.ShouldBeGreaterThan(20);
        foreach (var (name, operation) in operations)
        {
            operation.GetProperty("security").EnumerateArray().Any(r => r.TryGetProperty("ImportKey", out _)).ShouldBeTrue(name);
            operation.GetProperty("responses").TryGetProperty("401", out _).ShouldBeTrue(name);
        }
    }

    [Fact]
    public async Task AdminDocument_ImportOperation_HasJsonRequestBody()
    {
        using var document = await AdminDocumentAsync();

        document.RootElement.GetProperty("paths").GetProperty("/api/import/items").GetProperty("put")
            .GetProperty("requestBody").GetProperty("content").TryGetProperty("application/json", out _).ShouldBeTrue();
    }

    [Theory]
    [InlineData("401")]
    [InlineData("404")]
    public async Task AdminDocument_ImportOperation_DocumentsResponse(string status)
    {
        using var document = await AdminDocumentAsync();

        document.RootElement.GetProperty("paths").GetProperty("/api/import/items").GetProperty("put")
            .GetProperty("responses").TryGetProperty(status, out _).ShouldBeTrue();
    }

    private async Task<JsonDocument> PublicDocumentAsync() =>
        JsonDocument.Parse(await _factory.CreateClient().GetStringAsync(new Uri("/openapi/v1.json", UriKind.Relative), TestContext.Current.CancellationToken));

    private async Task<JsonDocument> AdminDocumentAsync() =>
        JsonDocument.Parse(await new AdminApiClient(_factory).Http.GetStringAsync(new Uri("/api/admin/openapi.json", UriKind.Relative), TestContext.Current.CancellationToken));

    private static List<string> Paths(JsonDocument document) =>
        [.. document.RootElement.GetProperty("paths").EnumerateObject().Select(p => p.Name)];

    private static IEnumerable<(string Name, JsonElement Operation)> Operations(JsonDocument document) =>
        document.RootElement.GetProperty("paths").EnumerateObject()
            .SelectMany(path => path.Value.EnumerateObject().Where(op => op.Name is "get" or "put" or "post" or "patch" or "delete").Select(op => ($"{op.Name.ToUpperInvariant()} {path.Name}", op.Value)));
}
