using System.Net;
using System.Text.Json;

namespace EorProvider.IntegrationTests.Features.Admin.ApiDocs;

/// <summary>
/// The admin OpenAPI document: <c>GET /api/admin/openapi.json</c> with <c>X-Import-Key</c>, <c>GET /{Admin:Path}/openapi.json</c>
/// and the Swagger UI page <c>/{Admin:Path}/swagger</c> behind the admin login; never at the public <c>/openapi/admin.json</c>.
/// </summary>
public sealed class AdminApiDocsTests : IAsyncLifetime
{
    private const string DocumentUrl = "/api/admin/openapi.json";

    private readonly ApiFactory _factory = new() { ImportApiKey = AdminClient.Key, AdminPath = AdminClient.Path };

    /// <summary>Every key-protected operation (path, method) the admin document must describe.</summary>
    public static TheoryData<string, string> Operations() => new()
    {
        { "/api/admin/providers", "get" },
        { "/api/admin/providers", "post" },
        { "/api/admin/providers/{id}", "get" },
        { "/api/admin/providers/{id}", "put" },
        { "/api/admin/providers/{id}", "delete" },
        { "/api/admin/providers/{id}/visibility", "patch" },
        { "/api/admin/providers/{id}/countries/{code}", "put" },
        { "/api/admin/providers/{id}/countries/{code}", "delete" },
        { "/api/admin/providers/{id}/terms/{kind}", "put" },
        { "/api/admin/providers/{id}/terms/{kind}", "delete" },
        { "/api/admin/providers/{id}/ratings/{platform}", "put" },
        { "/api/admin/providers/{id}/ratings/{platform}", "delete" },
        { "/api/admin/providers/{id}/prices", "post" },
        { "/api/admin/providers/{id}/prices/{priceId}", "put" },
        { "/api/admin/providers/{id}/prices/{priceId}", "delete" },
        { "/api/admin/providers/{id}/aliases", "post" },
        { "/api/admin/providers/{id}/aliases/{aliasId}", "delete" },
        { "/api/import/items", "put" },
    };

    /// <summary>Operations that read a JSON body (documented without binding it).</summary>
    public static TheoryData<string, string> BodyOperations() => new()
    {
        { "/api/admin/providers", "post" },
        { "/api/admin/providers/{id}", "put" },
        { "/api/admin/providers/{id}/visibility", "patch" },
        { "/api/admin/providers/{id}/countries/{code}", "put" },
        { "/api/admin/providers/{id}/terms/{kind}", "put" },
        { "/api/admin/providers/{id}/ratings/{platform}", "put" },
        { "/api/admin/providers/{id}/prices", "post" },
        { "/api/admin/providers/{id}/prices/{priceId}", "put" },
        { "/api/admin/providers/{id}/aliases", "post" },
        { "/api/import/items", "put" },
    };

    public ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        return ValueTask.CompletedTask;
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    // ---- GET /api/admin/openapi.json ----

    [Fact]
    public async Task Get_WithKey_ReturnsJsonNoStore()
    {
        var response = await new AdminApiClient(_factory).GetAsync(DocumentUrl);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/json");
        response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
        response.Headers.GetValues("X-Robots-Tag").ShouldBe(["noindex, nofollow"]);
    }

    [Fact]
    public async Task Get_WithoutKey_Returns401()
    {
        var response = await new AdminApiClient(_factory, key: null).GetAsync(DocumentUrl);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Get_NoKeyConfigured_Returns404()
    {
        await using var closed = new ApiFactory();

        var response = await new AdminApiClient(closed).GetAsync(DocumentUrl);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Theory]
    [MemberData(nameof(Operations))]
    public async Task Document_Operation_IsDescribed(string path, string method)
    {
        using var document = await DocumentAsync();

        Paths(document).GetProperty(path).TryGetProperty(method, out _).ShouldBeTrue($"{method.ToUpperInvariant()} {path} is missing");
    }

    [Fact]
    public async Task Document_Paths_AreOnlyAdminAndImport()
    {
        using var document = await DocumentAsync();

        Paths(document).EnumerateObject().Select(p => p.Name)
            .ShouldAllBe(name => name.StartsWith("/api/admin/providers", StringComparison.Ordinal) || name == "/api/import/items");
    }

    [Fact]
    public async Task Document_Paths_LeaveOutItsOwnUrl()
    {
        using var document = await DocumentAsync();

        Paths(document).TryGetProperty(DocumentUrl, out _).ShouldBeFalse();
    }

    [Theory]
    [MemberData(nameof(Operations))]
    public async Task Document_Operation_RequiresImportKey(string path, string method)
    {
        using var document = await DocumentAsync();

        var security = Paths(document).GetProperty(path).GetProperty(method).GetProperty("security");
        security.EnumerateArray().Any(requirement => requirement.TryGetProperty("ImportKey", out _)).ShouldBeTrue();
    }

    [Theory]
    [MemberData(nameof(Operations))]
    public async Task Document_Operation_Documents401And404(string path, string method)
    {
        using var document = await DocumentAsync();

        var responses = Paths(document).GetProperty(path).GetProperty(method).GetProperty("responses");
        responses.TryGetProperty("401", out _).ShouldBeTrue();
        responses.TryGetProperty("404", out _).ShouldBeTrue();
    }

    [Theory]
    [MemberData(nameof(BodyOperations))]
    public async Task Document_BodyOperation_HasJsonRequestBody(string path, string method)
    {
        using var document = await DocumentAsync();

        Paths(document).GetProperty(path).GetProperty(method).GetProperty("requestBody").GetProperty("content")
            .TryGetProperty("application/json", out _).ShouldBeTrue();
    }

    [Fact]
    public async Task Document_SecurityScheme_DescribesImportKeyHeader()
    {
        using var document = await DocumentAsync();

        var scheme = document.RootElement.GetProperty("components").GetProperty("securitySchemes").GetProperty("ImportKey");
        scheme.GetProperty("type").GetString().ShouldBe("apiKey");
        scheme.GetProperty("in").GetString().ShouldBe("header");
        scheme.GetProperty("name").GetString().ShouldBe("X-Import-Key");
    }

    [Fact]
    public async Task PublicOpenApiUrl_KeyConfigured_Returns404()
    {
        var response = await new AdminApiClient(_factory).GetAsync("/openapi/admin.json");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    // ---- behind the admin login ----

    [Fact]
    public async Task AdminPathDocument_Anonymous_RedirectsToLogin()
    {
        var admin = new AdminClient(_factory);

        var response = await admin.GetAsync(admin.Url("openapi.json"));

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        AdminClient.Location(response).ShouldStartWith(admin.Url("login"));
    }

    [Fact]
    public async Task AdminPathDocument_SignedIn_ReturnsAdminDocumentNoStore()
    {
        var admin = await new AdminClient(_factory).SignedInAsync();

        var response = await admin.GetAsync(admin.Url("openapi.json"));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Paths(document).TryGetProperty("/api/admin/providers", out _).ShouldBeTrue();
    }

    [Fact]
    public async Task AdminPathDocument_SignedInWithoutKeyHeader_DoesNotNeedKey()
    {
        var admin = await new AdminClient(_factory).SignedInAsync();
        admin.Http.DefaultRequestHeaders.Contains(AdminApiClient.Header).ShouldBeFalse(); // premise: only the cookie

        (await admin.GetAsync(admin.Url("openapi.json"))).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task SwaggerPage_Anonymous_RedirectsToLogin()
    {
        var admin = new AdminClient(_factory);

        var response = await admin.GetAsync(admin.Url("swagger"));

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        AdminClient.Location(response).ShouldStartWith(admin.Url("login"));
    }

    [Fact]
    public async Task SwaggerPage_SignedIn_LoadsAdminDocument()
    {
        var admin = await new AdminClient(_factory).SignedInAsync();

        var html = await admin.ReadAsync(admin.Url("swagger"));

        html.ShouldContain("id=\"swagger-ui\"", Case.Sensitive);
        html.ShouldContain($"url: \"{admin.Url("openapi.json")}\"", Case.Sensitive);
        html.ShouldContain("/swagger/swagger-ui-bundle.js", Case.Sensitive);
    }

    [Fact]
    public async Task SwaggerPage_Assets_AreServed()
    {
        var response = await _factory.CreateClient().GetAsync(new Uri("/swagger/swagger-ui-bundle.js", UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private async Task<JsonDocument> DocumentAsync()
    {
        var response = await new AdminApiClient(_factory).GetAsync(DocumentUrl);
        var json = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, json);
        return JsonDocument.Parse(json);
    }

    private static JsonElement Paths(JsonDocument document) => document.RootElement.GetProperty("paths");
}
