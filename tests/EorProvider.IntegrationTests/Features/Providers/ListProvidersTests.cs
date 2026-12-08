using System.Net;
using System.Net.Http.Json;
using EorProvider.Api.Features.Providers.ListProviders;
using EorProvider.Api.Infrastructure.Database.Entities;

namespace EorProvider.IntegrationTests.Features.Providers;

public sealed class ListProvidersTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new();

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(db => db.Providers.AddRange(
            new Provider { Name = "Beta EOR", Website = "https://beta.example", BasePriceUsd = 599, CountriesCovered = 150 },
            new Provider { Name = "Alpha EOR", Website = "https://alpha.example", BasePriceUsd = 399, CountriesCovered = 100 }));
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    [Fact]
    public async Task List_DefaultSort_ReturnsProvidersByName()
    {
        var providers = await _factory.CreateClient().GetFromJsonAsync<List<ProviderResponse>>(
            new Uri("/api/providers", UriKind.Relative), TestContext.Current.CancellationToken);

        providers.ShouldNotBeNull();
        providers.Select(p => p.Name).ShouldBe(["Alpha EOR", "Beta EOR"]);
    }

    [Fact]
    public async Task List_SortByPriceDescending_ReturnsMostExpensiveFirst()
    {
        var providers = await _factory.CreateClient().GetFromJsonAsync<List<ProviderResponse>>(
            new Uri("/api/providers?sort=-price", UriKind.Relative), TestContext.Current.CancellationToken);

        providers.ShouldNotBeNull();
        providers[0].BasePriceUsd.ShouldBe(599);
    }

    [Fact]
    public async Task List_UnknownSort_Returns400()
    {
        var response = await _factory.CreateClient().GetAsync(
            new Uri("/api/providers?sort=bogus", UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData("price")]
    [InlineData("-price")]
    [InlineData("countries")]
    public async Task List_ProviderWithoutPriceOrCountries_IsSortedLast(string sort)
    {
        await _factory.SeedAsync(db => db.Providers.Add(new Provider { Name = "Aardvark EOR" }));

        var providers = await _factory.CreateClient().GetFromJsonAsync<List<ProviderResponse>>(
            new Uri($"/api/providers?sort={sort}", UriKind.Relative), TestContext.Current.CancellationToken);

        providers.ShouldNotBeNull();
        providers[^1].ShouldBe(new ProviderResponse(providers[^1].Id, "Aardvark EOR", null, null, null));
    }
}
