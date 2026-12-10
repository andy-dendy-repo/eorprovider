using System.Net;
using EorProvider.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.IntegrationTests.Features.Admin.ProviderTerms;

/// <summary>
/// <c>/api/admin/providers/{id}/terms[/{kind}]</c>: list, upsert by kind and delete (204). Seed: <see cref="SiteSeed"/> (Alpha has a
/// charged deposit).
/// </summary>
public sealed class ProviderTermsEndpointTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new() { ImportApiKey = AdminClient.Key };
    private AdminApiClient _api = null!;
    private int _alphaId;

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(SiteSeed.Providers);
        _alphaId = await AdminApiClient.IdAsync(_factory, "alpha-eor");
        _api = new AdminApiClient(_factory);
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    [Fact]
    public async Task Get_Existing_ListsTerms()
    {
        var row = (await AdminApiClient.JsonAsync(await _api.GetAsync($"/{_alphaId}/terms"))).EnumerateArray().Single();

        row.GetProperty("kind").GetString().ShouldBe("Deposit");
        row.GetProperty("status").GetString().ShouldBe("Charged");
        row.GetProperty("text").GetString().ShouldBe("One month of salary.");
    }

    [Fact]
    public async Task Get_Unknown_Returns404() =>
        (await _api.GetAsync("/999999/terms")).StatusCode.ShouldBe(HttpStatusCode.NotFound);

    [Fact]
    public async Task Put_ExistingKindLowercase_UpdatesInPlaceAsManual()
    {
        var body = await AdminApiClient.JsonAsync(await _api.PutAsync($"/{_alphaId}/terms/deposit", Term("none", "No deposit.")));

        body.GetProperty("kind").GetString().ShouldBe("Deposit");
        body.GetProperty("status").GetString().ShouldBe("None");
        var stored = await _factory.QueryAsync(db => db.ProviderTerms.AsNoTracking().Where(t => t.ProviderId == _alphaId).ToListAsync());
        stored.Count.ShouldBe(1);
        stored[0].Text.ShouldBe("No deposit.");
        stored[0].VerifiedOn.ShouldBe(new DateOnly(2026, 12, 1));
        stored[0].SourceItemId.ShouldBeNull();
        (await _factory.QueryAsync(db => db.Providers.Where(p => p.Id == _alphaId).Select(p => p.UpdatedAt).SingleAsync()))
            .ShouldBeGreaterThan(SiteSeed.AlphaUpdated);
    }

    [Fact]
    public async Task Put_AfterProviderPageWasCached_PageShowsNewText()
    {
        var client = _factory.CreateClient();
        (await client.GetStringAsync(new Uri("/providers/alpha-eor", UriKind.Relative), TestContext.Current.CancellationToken))
            .ShouldNotContain("Two months up front.");

        await AdminApiClient.JsonAsync(await _api.PutAsync($"/{_alphaId}/terms/Deposit", Term("Charged", "Two months up front.")));

        (await client.GetStringAsync(new Uri("/providers/alpha-eor", UriKind.Relative), TestContext.Current.CancellationToken))
            .ShouldContain("Two months up front.");
    }

    [Fact]
    public async Task Put_UnknownKind_Returns400AtKind()
    {
        var errors = await AdminApiClient.ErrorsAsync(await _api.PutAsync($"/{_alphaId}/terms/Bribe", Term()));

        errors.Keys.ShouldBe(["kind"]);
        errors["kind"].Single().ShouldStartWith("Use one of: ");
    }

    [Theory]
    [InlineData(null, "Required.")]
    [InlineData("Maybe", "Use one of: NotPublished, Charged, None, Offered, NotOffered.")]
    public async Task Put_InvalidStatus_Returns400AtStatus(string? status, string message)
    {
        var errors = await AdminApiClient.ErrorsAsync(await _api.PutAsync($"/{_alphaId}/terms/FxMarkup", Term(status)));

        errors.Keys.ShouldBe(["status"]);
        errors["status"].ShouldBe([message]);
    }

    [Fact]
    public async Task Put_UnknownProvider_Returns404() =>
        (await _api.PutAsync("/999999/terms/Deposit", Term())).StatusCode.ShouldBe(HttpStatusCode.NotFound);

    [Fact]
    public async Task Delete_Existing_Returns204()
    {
        (await _api.DeleteAsync($"/{_alphaId}/terms/Deposit")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await _factory.QueryAsync(db => db.ProviderTerms.CountAsync(t => t.ProviderId == _alphaId))).ShouldBe(0);
    }

    [Theory]
    [InlineData("FxMarkup")]
    [InlineData("Bribe")]
    public async Task Delete_MissingOrUnknownKind_Returns404(string kind)
    {
        (await _api.DeleteAsync($"/{_alphaId}/terms/{kind}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        (await _factory.QueryAsync(db => db.ProviderTerms.CountAsync(t => t.ProviderId == _alphaId))).ShouldBe(1);
    }

    private static Dictionary<string, object?> Term(string? status = "Charged", string? text = "Deposit text") => new()
    {
        ["status"] = status,
        ["text"] = text,
        ["sourceUrl"] = "https://alpha.example/terms",
        ["verifiedOn"] = "2026-12-01",
    };
}
