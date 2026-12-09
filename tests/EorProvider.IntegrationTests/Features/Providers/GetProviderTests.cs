using System.Net;
using System.Net.Http.Json;
using EorProvider.Api.Features.Providers.GetProvider;

namespace EorProvider.IntegrationTests.Features.Providers;

/// <summary>GET /api/providers/{slug}. Seed: <see cref="SiteSeed"/>.</summary>
public sealed class GetProviderTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new();

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(SiteSeed.Providers);
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    [Fact]
    public async Task Get_KnownSlug_Returns200Json()
    {
        var response = await GetAsync("/api/providers/alpha-eor");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/json");
    }

    [Fact]
    public async Task Get_KnownSlug_ReturnsProviderFacts()
    {
        var details = await ReadAsync("/api/providers/alpha-eor");

        details.Slug.ShouldBe("alpha-eor");
        details.Name.ShouldBe("Alpha EOR");
        details.BasePriceUsd.ShouldBe(399);
        details.BasePriceCheckedOn.ShouldBe(new DateOnly(2026, 10, 15));
        details.BasePriceSourceUrl.ShouldBe("https://alpha.example/pricing");
        details.EntityModel.ShouldBe("OwnedEntities");
        details.Services.ShouldBe(["Eor"]);
        details.Aliases.ShouldBe(["alpha global"]);
        details.Terms.ShouldHaveSingleItem().Kind.ShouldBe("Deposit");
        details.Countries.ShouldHaveSingleItem().ShouldBe(new ProviderCountryDetails("US", "United States", "OwnedEntity"));
    }

    [Fact]
    public async Task Get_KnownSlug_AlternativesAreClosestPricedProvidersWithSlugs() =>
        (await ReadAsync("/api/providers/alpha-eor")).Alternatives.Select(a => a.Slug).ShouldBe(["beta-eor"]);

    [Theory]
    [InlineData("/api/providers/no-such-provider")]
    [InlineData("/api/providers/Bad_Slug")]
    public async Task Get_UnknownSlug_Returns404WithEmptyBody(string url)
    {
        var response = await GetAsync(url);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldBeEmpty();
    }

    private Task<HttpResponseMessage> GetAsync(string url) =>
        _factory.CreateClient().GetAsync(new Uri(url, UriKind.Relative), TestContext.Current.CancellationToken);

    private async Task<ProviderDetails> ReadAsync(string url)
    {
        var response = await GetAsync(url);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<ProviderDetails>(TestContext.Current.CancellationToken)).ShouldNotBeNull();
    }
}
