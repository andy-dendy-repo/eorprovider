using System.Net;
using System.Text.Json;
using EorProvider.IntegrationTests.Features.Admin;

namespace EorProvider.IntegrationTests.Infrastructure.OpenApi;

/// <summary>
/// Admin Swagger UI <c>/{Admin:Path}/swagger</c> and its document <c>/{Admin:Path}/swagger/admin.json</c>: admin login required
/// (anonymous → login page), <c>no-store</c> and <c>noindex</c>, absent when <c>Admin:Path</c> is unset.
/// </summary>
public sealed class AdminSwaggerTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new() { AdminPath = AdminClient.Path, ImportApiKey = AdminClient.Key };

    public ValueTask InitializeAsync()
    {
        _ = _factory.Server;
        return ValueTask.CompletedTask;
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    public static TheoryData<string> Urls() => ["swagger/index.html", "swagger/admin.json"];

    [Theory]
    [MemberData(nameof(Urls))]
    public async Task Get_Anonymous_RedirectsToLoginWithReturnUrl(string relative)
    {
        var anonymous = new AdminClient(_factory);

        var response = await anonymous.GetAsync(anonymous.Url(relative));

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        var location = AdminClient.Location(response);
        location.ShouldStartWith(anonymous.Url("login"), Case.Sensitive);
        Uri.UnescapeDataString(location).ShouldContain(anonymous.Url(relative), Case.Sensitive);
    }

    [Theory]
    [MemberData(nameof(Urls))]
    public async Task Get_Anonymous_HasNoStoreAndNoindex(string relative)
    {
        var anonymous = new AdminClient(_factory);

        var response = await anonymous.GetAsync(anonymous.Url(relative));

        AssertAdminHeaders(response);
    }

    [Theory]
    [MemberData(nameof(Urls))]
    public async Task Get_SignedIn_Returns200NoStoreNoindex(string relative)
    {
        var admin = await new AdminClient(_factory).SignedInAsync();

        var response = await admin.GetAsync(admin.Url(relative));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        AssertAdminHeaders(response);
    }

    [Fact]
    public async Task Get_SignedInIndex_PointsAtAdminDocument()
    {
        var admin = await new AdminClient(_factory).SignedInAsync();

        var html = await admin.ReadAsync(admin.Url("swagger/index.html"));
        var config = await admin.ReadAsync(admin.Url("swagger/index.js"));

        html.ShouldContain("<html");
        (html + config).ShouldContain($"{admin.Root}/swagger/admin.json", Case.Sensitive);
    }

    [Fact]
    public async Task Get_SignedInDocument_IsAdminDocumentWithImportKey()
    {
        var admin = await new AdminClient(_factory).SignedInAsync();

        using var document = JsonDocument.Parse(await admin.ReadAsync(admin.Url("swagger/admin.json")));

        document.RootElement.GetProperty("paths").TryGetProperty("/api/admin/providers/{id}/visibility", out _).ShouldBeTrue();
        document.RootElement.GetProperty("components").GetProperty("securitySchemes").TryGetProperty("ImportKey", out _).ShouldBeTrue();
    }

    [Fact]
    public async Task Get_SignedInPublicDocumentUnderAdminPath_Returns404()
    {
        var admin = await new AdminClient(_factory).SignedInAsync();

        (await admin.GetAsync(admin.Url("swagger/v1.json"))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Theory]
    [MemberData(nameof(Urls))]
    public async Task Get_AdminPathUnset_Returns404(string relative)
    {
        await using var closed = new ApiFactory();
        var client = new AdminClient(closed);

        (await client.GetAsync(client.Url(relative))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private static void AssertAdminHeaders(HttpResponseMessage response)
    {
        response.Headers.CacheControl?.NoStore.ShouldBe(true);
        response.Headers.GetValues("X-Robots-Tag").Single().ShouldContain("noindex", Case.Sensitive);
    }
}
