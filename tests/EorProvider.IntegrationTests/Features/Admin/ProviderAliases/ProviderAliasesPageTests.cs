using System.Net;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.IntegrationTests.Features.Admin.ProviderAliases;

/// <summary>Aliases tab <c>/{Admin:Path}/providers/{id}/aliases</c>: list, add, delete. Seed: <see cref="SiteSeed"/> (Alpha has "alpha global").</summary>
public sealed class ProviderAliasesPageTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new() { AdminPath = AdminClient.Path, ImportApiKey = AdminClient.Key };
    private AdminClient _admin = null!;
    private int _alphaId;
    private int _betaId;
    private int _aliasId;

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(SiteSeed.Providers);
        _alphaId = await AdminApiClient.IdAsync(_factory, "alpha-eor");
        _betaId = await AdminApiClient.IdAsync(_factory, "beta-eor");
        _aliasId = await _factory.QueryAsync(db => db.ProviderAliases.Where(a => a.ProviderId == _alphaId).Select(a => a.Id).SingleAsync());
        _admin = await new AdminClient(_factory).SignedInAsync();
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    private string TabUrl(int id) => _admin.Url($"providers/{id}/aliases");

    [Fact]
    public async Task Get_ListsAliases()
    {
        var html = await _admin.ReadAsync(TabUrl(_alphaId));

        html.ShouldContain("alpha global");
        html.ShouldContain($"action=\"{TabUrl(_alphaId)}?handler=delete&aliasId={_aliasId}\"", Case.Sensitive);
    }

    [Fact]
    public async Task PostAdd_Valid_AddsNormalizedAndRedirectsWithNotice()
    {
        var response = await _admin.PostFormAsync($"{TabUrl(_betaId)}?handler=add", [new("Input.Alias", " Beta  Global ")], TabUrl(_betaId));

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        AdminClient.Location(response).ShouldBe(TabUrl(_betaId) + "?notice=added");
        (await _factory.QueryAsync(db => db.ProviderAliases.Where(a => a.ProviderId == _betaId).Select(a => a.Alias).SingleAsync())).ShouldBe("beta global");
    }

    [Fact]
    public async Task PostAdd_TakenByOtherProvider_Returns400WithPostedValue()
    {
        var response = await _admin.PostFormAsync($"{TabUrl(_betaId)}?handler=add", [new("Input.Alias", "Alpha Global")], TabUrl(_betaId));

        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, html);
        html.ShouldContain("Another provider already has this alias.");
        html.ShouldContain("value=\"Alpha Global\"", Case.Sensitive);
    }

    [Fact]
    public async Task PostDelete_Existing_DeletesAndRedirects()
    {
        var response = await _admin.PostFormAsync($"{TabUrl(_alphaId)}?handler=delete&aliasId={_aliasId}", [], TabUrl(_alphaId));

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        AdminClient.Location(response).ShouldBe(TabUrl(_alphaId) + "?notice=deleted");
        (await _factory.QueryAsync(db => db.ProviderAliases.AnyAsync(a => a.Id == _aliasId))).ShouldBeFalse();
    }

    [Fact]
    public async Task PostDelete_AliasOfAnotherProvider_Returns404() =>
        (await _admin.PostFormAsync($"{TabUrl(_betaId)}?handler=delete&aliasId={_aliasId}", [], TabUrl(_betaId))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
}
