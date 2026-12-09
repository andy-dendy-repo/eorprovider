using EorProvider.Api.Domain;
using EorProvider.Api.Features.Admin.ListProviders;

namespace EorProvider.IntegrationTests.Features.Admin.ListProviders;

/// <summary><c>GET /api/admin/providers?q=&amp;page=</c>: same query as the admin home page. Seed: <see cref="SiteSeed"/>.</summary>
public sealed class AdminListProvidersEndpointTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new() { ImportApiKey = AdminClient.Key };
    private AdminApiClient _api = null!;

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(SiteSeed.Providers);
        _api = new AdminApiClient(_factory);
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    [Fact]
    public async Task Get_NoQuery_ListsEveryProviderByName()
    {
        var list = await ListAsync(string.Empty);

        list.Items.Select(p => p.Name).ShouldBe(["Alpha EOR", "Beta EOR", "Legacy EOR", "Thin Co"]);
        (list.Page, list.PageSize, list.Total).ShouldBe((1, AdminProviderListQuery.PageSize, 4));
    }

    [Fact]
    public async Task Get_NoQuery_ReturnsRowFields()
    {
        var alpha = (await ListAsync(string.Empty)).Items[0];

        (alpha.Slug, alpha.Website, alpha.BasePriceUsd, alpha.CountriesCovered, alpha.UpdatedAt, alpha.IsVisible)
            .ShouldBe(("alpha-eor", "https://alpha.example", (int?)399, (int?)100, SiteSeed.AlphaUpdated, true));
    }

    [Theory]
    [InlineData("beta", "Beta EOR")]
    [InlineData("THIN-co", "Thin Co")]
    public async Task Get_Search_FiltersByNameOrSlug(string q, string expected)
    {
        var list = await ListAsync("?q=" + Uri.EscapeDataString(q));

        list.Items.Select(p => p.Name).ShouldBe([expected]);
        list.Total.ShouldBe(1);
    }

    [Fact]
    public async Task Get_SecondPage_ReturnsRest()
    {
        await _factory.SeedAsync(db => db.Providers.AddRange(Enumerable.Range(1, AdminProviderListQuery.PageSize)
            .Select(i => new Provider { Name = $"Zz Bulk {i:D3}", Slug = $"zz-bulk-{i:D3}" })));

        var list = await ListAsync("?page=2");

        list.Page.ShouldBe(2);
        list.Total.ShouldBe(54);
        list.Items.Select(p => p.Name).ShouldBe(["Zz Bulk 047", "Zz Bulk 048", "Zz Bulk 049", "Zz Bulk 050"]);
    }

    [Theory]
    [InlineData("?page=0")]
    [InlineData("?page=99")]
    public async Task Get_PageOutOfRange_IsClamped(string query) =>
        (await ListAsync(query)).Page.ShouldBe(1);

    private async Task<AdminProviderListResponse> ListAsync(string query) =>
        await AdminApiClient.ReadAsync<AdminProviderListResponse>(await _api.GetAsync(AdminApiClient.Providers() + query));
}
