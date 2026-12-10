using System.Net;
using System.Text.Json;
using EorProvider.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.IntegrationTests.Features.Admin.ListProviders;

/// <summary>
/// <c>GET /api/admin/providers?q=&amp;page=</c>: every provider, hidden ones included, in the public order (sort order, unset last,
/// then name). Seed: <see cref="SiteSeed"/> with Beta hidden, no sort orders.
/// </summary>
public sealed class AdminListProvidersEndpointTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new() { ImportApiKey = AdminClient.Key };
    private AdminApiClient _api = null!;

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(SiteSeed.Providers);
        await _factory.QueryAsync(db => db.Providers.Where(p => p.Slug == "beta-eor").ExecuteUpdateAsync(s => s.SetProperty(p => p.IsVisible, false)));
        _api = new AdminApiClient(_factory);
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    [Fact]
    public async Task Get_NoSortOrders_ListsEveryProviderByNameIncludingHidden()
    {
        var body = await AdminApiClient.JsonAsync(await _api.GetAsync(""));

        Items(body).Select(i => i.GetProperty("name").GetString()).ShouldBe(["Alpha EOR", "Beta EOR", "Legacy EOR", "Thin Co"]);
        Items(body).Single(i => i.GetProperty("slug").GetString() == "beta-eor").GetProperty("isVisible").GetBoolean().ShouldBeFalse();
        Items(body).Single(i => i.GetProperty("slug").GetString() == "alpha-eor").GetProperty("isVisible").GetBoolean().ShouldBeTrue();
        body.GetProperty("total").GetInt32().ShouldBe(4);
        body.GetProperty("page").GetInt32().ShouldBe(1);
        body.GetProperty("totalPages").GetInt32().ShouldBe(1);
    }

    [Fact]
    public async Task Get_WithSortOrders_ListsInSortOrderUnsetLastByNameIncludingHidden()
    {
        await SetSortOrderAsync("thin-co", 3);
        await SetSortOrderAsync("beta-eor", 1);

        var body = await AdminApiClient.JsonAsync(await _api.GetAsync(""));

        Items(body).Select(i => i.GetProperty("name").GetString()).ShouldBe(["Beta EOR", "Thin Co", "Alpha EOR", "Legacy EOR"]);
    }

    [Fact]
    public async Task Get_Item_HasSortOrderOrNull()
    {
        await SetSortOrderAsync("thin-co", 4826);

        var items = Items(await AdminApiClient.JsonAsync(await _api.GetAsync("")));

        items.Single(i => i.GetProperty("slug").GetString() == "thin-co").GetProperty("sortOrder").GetInt32().ShouldBe(4826);
        items.Single(i => i.GetProperty("slug").GetString() == "alpha-eor").GetProperty("sortOrder").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Theory]
    [InlineData("BETA", "Beta EOR")]
    [InlineData("thin-co", "Thin Co")]
    public async Task Get_Search_FiltersByNameOrSlug(string q, string expected)
    {
        var body = await AdminApiClient.JsonAsync(await _api.GetAsync($"?q={Uri.EscapeDataString(q)}"));

        Items(body).Select(i => i.GetProperty("name").GetString()).ShouldBe([expected]);
    }

    [Fact]
    public async Task Get_PageBeyondEnd_IsClamped()
    {
        await _factory.SeedAsync(db => db.Providers.AddRange(Enumerable.Range(1, 60).Select(i => new Provider { Name = $"Bulk {i:D2}" })));

        var body = await AdminApiClient.JsonAsync(await _api.GetAsync("?page=9"));

        body.GetProperty("page").GetInt32().ShouldBe(2);
        body.GetProperty("totalPages").GetInt32().ShouldBe(2);
        Items(body).Count.ShouldBe(14);
    }

    [Fact]
    public async Task Get_NonNumericPage_Returns400() =>
        (await _api.GetAsync("?page=abc")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

    private Task<int> SetSortOrderAsync(string slug, int? sortOrder) =>
        _factory.QueryAsync(db => db.Providers.IgnoreQueryFilters().Where(p => p.Slug == slug)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.SortOrder, sortOrder)));

    private static List<JsonElement> Items(JsonElement body) => [.. body.GetProperty("items").EnumerateArray()];
}
