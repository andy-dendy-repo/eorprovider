using System.Net;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.IntegrationTests.Features.Admin;

/// <summary>
/// What the five fact pages (<c>/{Admin:Path}/providers/{id}/countries|prices|terms|ratings|aliases</c>) share: login required,
/// 404 for an unknown provider, hidden providers editable, antiforgery token present even without rows. Seed: <see cref="SiteSeed"/>.
/// </summary>
public sealed class FactPagesTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new() { AdminPath = AdminClient.Path, ImportApiKey = AdminClient.Key };
    private AdminClient _admin = null!;
    private int _betaId;

    public static TheoryData<string> Kinds() => new("countries", "prices", "terms", "ratings", "aliases");

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(SiteSeed.Providers);
        _betaId = await _factory.QueryAsync(db => db.Providers.Where(p => p.Slug == "beta-eor").Select(p => p.Id).SingleAsync());
        _admin = await new AdminClient(_factory).SignedInAsync();
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task Get_Anonymous_RedirectsToLogin(string kind)
    {
        var anonymous = new AdminClient(_factory);

        var response = await anonymous.GetAsync(anonymous.Url($"providers/{_betaId}/{kind}"));

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        AdminClient.Location(response).ShouldStartWith(anonymous.Url("login"));
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task Get_UnknownProvider_Returns404(string kind)
    {
        var response = await _admin.GetAsync(_admin.Url($"providers/999999/{kind}"));

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task Get_HiddenProvider_Returns200(string kind)
    {
        await _factory.QueryAsync(db => db.Providers.Where(p => p.Id == _betaId).ExecuteUpdateAsync(s => s.SetProperty(p => p.IsVisible, false)));

        var html = await _admin.ReadAsync(_admin.Url($"providers/{_betaId}/{kind}"));

        html.ShouldContain("Beta EOR", Case.Sensitive);
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task Get_ProviderWithoutRows_FormHasAntiforgeryToken(string kind)
    {
        var token = await _admin.TokenAsync(_admin.Url($"providers/{_betaId}/{kind}")); // Beta has no facts and no aliases

        token.ShouldNotBeNullOrEmpty();
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task Get_Page_IsNoStoreAndNoIndex(string kind)
    {
        var response = await _admin.GetAsync(_admin.Url($"providers/{_betaId}/{kind}"));

        response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
        response.Headers.GetValues("X-Robots-Tag").ShouldHaveSingleItem().ShouldContain("noindex");
    }
}
