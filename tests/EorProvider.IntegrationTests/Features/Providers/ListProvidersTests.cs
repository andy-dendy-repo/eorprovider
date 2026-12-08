using System.Net;
using System.Net.Http.Json;
using EorProvider.Api.Features.Providers.ListProviders;

namespace EorProvider.IntegrationTests.Features.Providers;

public sealed class ListProvidersTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new();

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which creates the schema
        await _factory.ExecuteAsync("""
            INSERT INTO providers (name, website, base_price_usd, countries_covered) VALUES
                ('Beta EOR',  'https://beta.example',  599, 150),
                ('Alpha EOR', 'https://alpha.example', 399, 100);
            """);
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
}
