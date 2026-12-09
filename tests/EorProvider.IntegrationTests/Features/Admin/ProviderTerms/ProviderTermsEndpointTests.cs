using System.Net;
using EorProvider.Api.Features.Admin.ProviderTerms;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.IntegrationTests.Features.Admin.ProviderTerms;

/// <summary><c>PUT/DELETE /api/admin/providers/{id}/terms/{kind}</c>. Seed: <see cref="SiteSeed"/> (Alpha has a deposit term).</summary>
public sealed class ProviderTermsEndpointTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new() { ImportApiKey = AdminClient.Key };
    private AdminApiClient _api = null!;
    private int _alphaId;

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(SiteSeed.Providers);
        _alphaId = await _factory.QueryAsync(db => db.Providers.Where(p => p.Slug == "alpha-eor").Select(p => p.Id).SingleAsync());
        _api = new AdminApiClient(_factory);
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    [Fact]
    public async Task Put_NewKind_Returns201WithRowAndLocation()
    {
        var response = await PutAsync(_alphaId, "setup-fee", Body());

        var row = await AdminApiClient.ReadAsync<ProviderTermRow>(response, HttpStatusCode.Created);
        (row.Kind, row.Status, row.Text, row.SourceUrl, row.VerifiedOn, row.Manual)
            .ShouldBe(("setup-fee", "none", "No setup fee.", "https://alpha.example/terms", new DateOnly(2026, 11, 1), true));
        response.Headers.Location.ShouldNotBeNull().OriginalString.ShouldBe($"/api/admin/providers/{_alphaId}/terms/setup-fee");
    }

    [Fact]
    public async Task Put_ExistingKind_Returns200AndReplacesRow()
    {
        var response = await PutAsync(_alphaId, "deposit", Body());

        (await AdminApiClient.ReadAsync<ProviderTermRow>(response)).Text.ShouldBe("No setup fee.");
        (await CountAsync()).ShouldBe(1);
    }

    [Fact]
    public async Task Put_CSharpKindName_IsAccepted()
    {
        var response = await PutAsync(_alphaId, "SetupFee", Body());

        (await AdminApiClient.ReadAsync<ProviderTermRow>(response, HttpStatusCode.Created)).Kind.ShouldBe("setup-fee");
    }

    [Theory]
    [InlineData("tip")]
    [InlineData("1")]
    public async Task Put_UnknownKind_Returns400AtKind(string kind)
    {
        var response = await PutAsync(_alphaId, kind, Body());

        (await AdminApiClient.ErrorsAsync(response)).Keys.ShouldBe(["kind"]);
    }

    [Theory]
    [InlineData("""{}""", "status")]
    [InlineData("""{"status":"maybe"}""", "status")]
    [InlineData("""{"status":"charged","sourceUrl":"javascript:alert(1)"}""", "sourceUrl")]
    public async Task Put_InvalidBody_Returns400AtField(string json, string field)
    {
        var response = await _api.SendJsonTextAsync(HttpMethod.Put, Url(_alphaId, "deposit"), json);

        (await AdminApiClient.ErrorsAsync(response)).Keys.ShouldBe([field]);
    }

    [Fact]
    public async Task Put_UnknownProvider_Returns404()
    {
        var response = await PutAsync(999_999, "deposit", Body());

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Delete_Existing_Returns204AndRemovesRow()
    {
        var response = await _api.DeleteAsync(Url(_alphaId, "deposit"));

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await CountAsync()).ShouldBe(0);
    }

    [Theory]
    [InlineData("setup-fee")]
    [InlineData("tip")]
    public async Task Delete_KindNotStoredOrUnknown_Returns404(string kind)
    {
        var response = await _api.DeleteAsync(Url(_alphaId, kind));

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Delete_UnknownProvider_Returns404()
    {
        var response = await _api.DeleteAsync(Url(999_999, "deposit"));

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private static object Body() => new
    {
        status = "none",
        text = "No setup fee.",
        sourceUrl = "https://alpha.example/terms",
        verifiedOn = "2026-11-01",
    };

    private static string Url(int id, string kind) => AdminApiClient.Providers($"/{id}/terms/{kind}");

    private Task<HttpResponseMessage> PutAsync(int id, string kind, object body) => _api.SendAsync(HttpMethod.Put, Url(id, kind), body);

    private Task<int> CountAsync() => _factory.QueryAsync(db => db.ProviderTerms.CountAsync(f => f.ProviderId == _alphaId));
}
