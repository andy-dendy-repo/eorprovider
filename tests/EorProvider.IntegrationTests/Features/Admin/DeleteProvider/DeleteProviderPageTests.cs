using System.Net;
using EorProvider.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.IntegrationTests.Features.Admin.DeleteProvider;

/// <summary>
/// <c>/{Admin:Path}/providers/{id}/delete</c>: confirmation page, permanent delete that cascades facts and aliases and unlinks source
/// items, and immediate eviction of the cached public pages. Seed: <see cref="SiteSeed"/> plus one source item linked to Alpha.
/// </summary>
public sealed class DeleteProviderPageTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new() { AdminPath = AdminClient.Path, ImportApiKey = AdminClient.Key };
    private AdminClient _admin = null!;
    private int _alphaId;

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(SiteSeed.Providers);
        _alphaId = await _factory.QueryAsync(db => db.Providers.Where(p => p.Slug == "alpha-eor").Select(p => p.Id).SingleAsync());
        await _factory.SeedAsync(db => db.Sources.Add(new Source
        {
            Key = "besteor",
            Name = "Best EOR",
            BaseUrl = "https://besteor.example",
            Items =
            [
                new SourceItem { Url = "https://besteor.example/alpha", ContentHash = new string('a', 64), ProviderId = _alphaId },
            ],
        }));
        _admin = await new AdminClient(_factory).SignedInAsync();
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    [Fact]
    public async Task Get_Existing_ShowsWhatWillBeDeleted()
    {
        var html = await _admin.ReadAsync(DeleteUrl(_alphaId));

        html.ShouldContain("Delete Alpha EOR?");
        html.ShouldContain("/providers/alpha-eor will return 404");
        html.ShouldContain("1 price(s), 1 term(s), 1 country fact(s), 0 rating(s)");
        html.ShouldContain("1 alias(es)");
        html.ShouldContain("1 source item(s) are kept but unlinked");
    }

    [Fact]
    public async Task Post_Existing_DeletesAndRedirectsWithNotice()
    {
        var response = await DeleteAsync(_alphaId);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        AdminClient.Location(response).ShouldBe(_admin.Url() + "?deleted=Alpha%20EOR");
        (await _factory.QueryAsync(db => db.Providers.AnyAsync(p => p.Id == _alphaId))).ShouldBeFalse();
        (await _factory.QueryAsync(db => db.Providers.CountAsync())).ShouldBe(3);
    }

    [Fact]
    public async Task Post_Existing_CascadesFactsAndAliases()
    {
        await DeleteAsync(_alphaId);

        (await _factory.QueryAsync(db => db.ProviderPrices.CountAsync(x => x.ProviderId == _alphaId))).ShouldBe(0);
        (await _factory.QueryAsync(db => db.ProviderTerms.CountAsync(x => x.ProviderId == _alphaId))).ShouldBe(0);
        (await _factory.QueryAsync(db => db.ProviderCountries.CountAsync(x => x.ProviderId == _alphaId))).ShouldBe(0);
        (await _factory.QueryAsync(db => db.ProviderAliases.CountAsync(x => x.ProviderId == _alphaId))).ShouldBe(0);
    }

    [Fact]
    public async Task Post_Existing_KeepsSourceItemUnlinked()
    {
        await DeleteAsync(_alphaId);

        var item = await _factory.QueryAsync(db => db.SourceItems.AsNoTracking().SingleAsync());
        item.Url.ShouldBe("https://besteor.example/alpha");
        item.ProviderId.ShouldBeNull();
    }

    [Fact]
    public async Task Post_ExistingAfterPublicPagesWereCached_RemovesProviderEverywhere()
    {
        var client = _factory.CreateClient();
        (await ReadPublicAsync(client, "/providers/alpha-eor")).ShouldContain("Alpha EOR");
        (await ReadPublicAsync(client, "/")).ShouldContain("Alpha EOR");
        (await ReadPublicAsync(client, "/sitemap.xml")).ShouldContain("/providers/alpha-eor<");
        (await ReadPublicAsync(client, "/llms.txt")).ShouldContain("Alpha EOR");

        (await DeleteAsync(_alphaId)).StatusCode.ShouldBe(HttpStatusCode.Redirect);

        (await client.GetAsync(new Uri("/providers/alpha-eor", UriKind.Relative), TestContext.Current.CancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ReadPublicAsync(client, "/")).ShouldNotContain("Alpha EOR");
        (await ReadPublicAsync(client, "/sitemap.xml")).ShouldNotContain("/providers/alpha-eor<");
        (await ReadPublicAsync(client, "/llms.txt")).ShouldNotContain("Alpha EOR");
    }

    [Fact]
    public async Task Post_ProviderDeletedTwice_SecondReturns404()
    {
        var token = await _admin.TokenAsync(DeleteUrl(_alphaId));
        (await _admin.PostRawAsync(DeleteUrl(_alphaId), [new("__RequestVerificationToken", token)])).StatusCode.ShouldBe(HttpStatusCode.Redirect);

        var response = await _admin.PostRawAsync(DeleteUrl(_alphaId), [new("__RequestVerificationToken", token)]);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await _factory.QueryAsync(db => db.Providers.CountAsync())).ShouldBe(3);
    }

    [Theory]
    [InlineData("providers/999999/delete")]
    [InlineData("providers/0/delete")]
    [InlineData("providers/abc/delete")]
    [InlineData("providers/new/delete")]
    public async Task Get_InvalidOrUnknownId_Returns404(string relative)
    {
        var response = await _admin.GetAsync(_admin.Url(relative));

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Post_UnknownId_Returns404AndDeletesNothing()
    {
        var response = await _admin.PostFormAsync(DeleteUrl(999999), [], DeleteUrl(_alphaId));

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await _factory.QueryAsync(db => db.Providers.CountAsync())).ShouldBe(4);
    }

    [Fact]
    public async Task Post_WithoutAntiforgeryToken_Returns400AndDeletesNothing()
    {
        var response = await _admin.PostRawAsync(DeleteUrl(_alphaId), []);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await _factory.QueryAsync(db => db.Providers.CountAsync())).ShouldBe(4);
    }

    [Fact]
    public async Task Post_Anonymous_RedirectsToLoginAndDeletesNothing()
    {
        var anonymous = new AdminClient(_factory);

        var response = await anonymous.PostRawAsync(DeleteUrl(_alphaId), []);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        AdminClient.Location(response).ShouldStartWith(anonymous.Url("login"), Case.Sensitive);
        (await _factory.QueryAsync(db => db.Providers.CountAsync())).ShouldBe(4);
    }

    private string DeleteUrl(int id) => _admin.Url($"providers/{id}/delete");

    private Task<HttpResponseMessage> DeleteAsync(int id) => _admin.PostFormAsync(DeleteUrl(id), []);

    private static async Task<string> ReadPublicAsync(HttpClient client, string url)
    {
        var response = await client.GetAsync(new Uri(url, UriKind.Relative), TestContext.Current.CancellationToken);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, url);
        return body;
    }
}
