using System.Net;
using System.Net.Http.Json;
using EorProvider.Api.Features.Import.UpsertSourceItem;
using EorProvider.Api.Infrastructure.Database.Entities;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.IntegrationTests.Infrastructure.Web;

/// <summary>Pages and SEO files are output-cached (tag "providers"); an import evicts them, direct DB writes do not.</summary>
public sealed class OutputCacheTests : IAsyncLifetime
{
    private const string Key = "test-import-key";

    private readonly ApiFactory _factory = new() { ImportApiKey = Key };

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(SiteSeed.Providers);
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    [Theory]
    [InlineData("/")]
    [InlineData("/llms.txt")]
    [InlineData("/sitemap.xml")]
    public async Task Get_DirectDbWriteAfterFirstRequest_ServesCachedResponse(string url)
    {
        (await ReadAsync(url)).ShouldNotContain("zeta");

        await _factory.SeedAsync(db => db.Providers.Add(Zeta()));

        (await ReadAsync(url)).ShouldNotContain("zeta");
    }

    [Theory]
    [InlineData("/", "Zeta Global")]
    [InlineData("/llms.txt", "Zeta Global")]
    [InlineData("/sitemap.xml", "/providers/zeta-global")]
    public async Task Put_Import_EvictsCachedPages(string url, string expected)
    {
        (await ReadAsync(url)).ShouldNotContain(expected);

        await ImportZetaAsync();

        (await ReadAsync(url)).ShouldContain(expected);
    }

    [Fact]
    public async Task Get_Api_IsNotCached()
    {
        (await ReadAsync("/api/providers")).ShouldNotContain("zeta");

        await _factory.SeedAsync(db => db.Providers.Add(Zeta()));

        (await ReadAsync("/api/providers")).ShouldContain("zeta-global");
    }

    [Theory]
    [InlineData("/?")]
    [InlineData("/?&")]
    public async Task Get_EmptyQueryFirst_DoesNotCacheNoIndexForHome(string firstUrl)
    {
        await ReadAsync(firstUrl); // shares the cache key with "/"

        Html.Robots(await ReadAsync("/")).ShouldBe(PageMeta.IndexRobots);
    }

    [Fact]
    public async Task Get_NotFound_IsNotCached()
    {
        var client = _factory.CreateClient();
        var url = new Uri("/providers/zeta-global", UriKind.Relative);
        (await client.GetAsync(url, TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        await _factory.SeedAsync(db => db.Providers.Add(Zeta()));

        (await client.GetAsync(url, TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Get_BadRequest_IsNotCached()
    {
        var client = _factory.CreateClient();
        var url = new Uri("/?page=abc", UriKind.Relative);
        (await client.GetAsync(url, TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await client.GetAsync(url, TestContext.Current.CancellationToken)).Headers.Age.ShouldBeNull();
    }

    [Fact]
    public async Task Put_UnchangedReimport_KeepsUpdatedAtAndCache()
    {
        await ImportZetaAsync();
        var first = await _factory.QueryAsync(db => db.Providers.Where(p => p.Slug == "zeta-global").Select(p => p.UpdatedAt).SingleAsync());
        var home = await ReadAsync("/"); // cached now
        await Task.Delay(50, TestContext.Current.CancellationToken);
        await _factory.SeedAsync(db => db.Providers.Add(new Provider { Name = "Omega Direct", Slug = "omega-direct", BasePriceUsd = 300 }));

        await ImportZetaAsync(); // same payload: Unchanged

        var second = await _factory.QueryAsync(db => db.Providers.Where(p => p.Slug == "zeta-global").Select(p => p.UpdatedAt).SingleAsync());
        second.ShouldBe(first);
        (await ReadAsync("/")).ShouldNotContain("Omega Direct"); // no eviction for a no-op import
        home.ShouldNotContain("Omega Direct");
    }

    private async Task<string> ReadAsync(string url)
    {
        var response = await _factory.CreateClient().GetAsync(new Uri(url, UriKind.Relative), TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
    }

    private async Task ImportZetaAsync()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Import-Key", Key);
        var request = new UpsertSourceItemRequest(
            new SourceRequest("besteor", "Best EOR", "https://besteor.example", "Html", null),
            "https://besteor.example/zeta",
            null,
            "ProviderProfile",
            new ProviderRequest("Zeta Global", null, null, null, null, null, ["Eor"], 120, null,
                [new PriceRequest("Eor", null, null, "Published", 49900, "USD", 49900, "PerEmployeeMonth", "Monthly", true, null, null, null)],
                null, null, null));

        var response = await client.PutAsJsonAsync(new Uri("/api/import/items", UriKind.Relative), request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    private static Provider Zeta() => new()
    {
        Name = "Zeta Global",
        Slug = "zeta-global",
        BasePriceUsd = 499,
        CountriesCovered = 120,
        UpdatedAt = SiteSeed.BetaUpdated,
    };
}
