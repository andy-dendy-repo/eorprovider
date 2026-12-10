using System.Net;
using EorProvider.Api.Domain;

namespace EorProvider.IntegrationTests.Features.Providers;

/// <summary>
/// The listing at <c>/</c> keeps the editors' order and has no user sorting. Seed: <see cref="SiteSeed"/> with editor order
/// Thin 4826, Beta 7351, Alpha and Legacy unset, plus Aaa (no slug, unset), so the public order is Thin, Beta, then the unset
/// ones by name (Aaa, Alpha, Legacy): different from name, price and insertion order. The odd numbers make a leak easy to spot.
/// </summary>
public sealed class ProvidersPageOrderTests : IAsyncLifetime
{
    private static readonly string[] EditorOrder = ["T Thin Co", "B Beta EOR", "A Aaa EOR", "A Alpha EOR", "L Legacy EOR"];

    private readonly ApiFactory _factory = new();

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(SiteSeed.Providers);
        await _factory.SeedAsync(db =>
        {
            db.Providers.Single(p => p.Slug == "thin-co").SortOrder = 4826;
            db.Providers.Single(p => p.Slug == "beta-eor").SortOrder = 7351;
            db.Providers.Add(new Provider { Name = "Aaa EOR", BasePriceUsd = 450, UpdatedAt = SiteSeed.AlphaUpdated });
        });
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    [Fact]
    public async Task Get_Seeded_RowsFollowSortOrderWithUnsetLastByName() =>
        Html.CellTexts(await GetHtmlAsync("/"), "Provider").ShouldBe(EditorOrder);

    [Fact]
    public async Task Get_Seeded_ItemListPositionsFollowEditorOrder()
    {
        using var jsonLd = Html.JsonLd(await GetHtmlAsync("/"));

        var items = Html.Nodes(jsonLd, "ItemList").ShouldHaveSingleItem().GetProperty("itemListElement").EnumerateArray().ToList();
        items.Select(i => i.GetProperty("name").GetString()).ShouldBe(["Thin Co", "Beta EOR", "Aaa EOR", "Alpha EOR", "Legacy EOR"]);
        items.Select(i => i.GetProperty("position").GetInt32()).ShouldBe([1, 2, 3, 4, 5]);
    }

    [Fact]
    public async Task Get_Filter_KeepsEditorOrder() =>
        Html.CellTexts(await GetHtmlAsync("/?hasPrice=true"), "Provider").ShouldBe(["B Beta EOR", "A Aaa EOR", "A Alpha EOR", "L Legacy EOR"]);

    [Theory]
    [InlineData("/?sort=name")]
    [InlineData("/?sort=-price")]
    [InlineData("/?sort=completeness")]
    [InlineData("/?sort=bogus")]
    [InlineData("/?sort=")]
    public async Task Get_SortQuery_IsIgnored(string url) =>
        Html.CellTexts(await GetHtmlAsync(url), "Provider").ShouldBe(EditorOrder);

    [Fact]
    public async Task Get_SortQuery_KeepsRootCanonical() =>
        Html.Canonical(await GetHtmlAsync("/?sort=-price")).ShouldBe("https://eorprovider.com/");

    [Fact]
    public async Task Get_SortQuery_IsNotKeptInFilterForm() =>
        Html.Slice(await GetHtmlAsync("/?sort=-price"), "<form id=\"filters\"", "</form>").ShouldNotContain("name=\"sort\"", Case.Sensitive);

    [Fact]
    public async Task Get_SortQuery_IsDroppedFromPageLinks()
    {
        var pagination = Html.Slice(await GetHtmlAsync("/?sort=name&pageSize=2"), "<ul class=\"pagination\"", "</ul>");

        pagination.ShouldContain("page=2", Case.Sensitive);
        pagination.ShouldNotContain("sort", Case.Insensitive);
    }

    [Fact]
    public async Task Get_Seeded_HeadersHaveNoSortLinksOrAriaSort()
    {
        var thead = Html.Slice(await GetHtmlAsync("/"), "<thead", "</thead>");

        thead.ShouldNotContain("<a ", Case.Insensitive);
        thead.ShouldNotContain("aria-sort", Case.Insensitive);
    }

    [Fact]
    public async Task Get_Seeded_HasNoMobileSortNavOrSortLinks()
    {
        var html = await GetHtmlAsync("/");

        html.ShouldNotContain("sort-nav", Case.Sensitive);
        html.ShouldNotContain("Sort by", Case.Insensitive);
        html.ShouldNotContain("sort=", Case.Insensitive);
    }

    [Fact]
    public async Task Get_Seeded_DoesNotRevealSortOrder()
    {
        var html = await GetHtmlAsync("/");

        html.ShouldNotContain("4826", Case.Sensitive);
        html.ShouldNotContain("7351", Case.Sensitive);
        html.ShouldNotContain("sortOrder", Case.Insensitive);
        html.ShouldNotContain("sort order", Case.Insensitive);
    }

    [Fact]
    public async Task Get_Seeded_NoPaidPlacementsCardSaysEditorsSetTheOrder() =>
        WebUtility.HtmlDecode(await GetHtmlAsync("/")).ShouldContain(
            "Providers cannot pay for placement or ranking. The order of the list is set by the EOR Provider editors.", Case.Sensitive);

    [Fact]
    public async Task Get_Seeded_HasNoCompletenessCopy()
    {
        var html = await GetHtmlAsync("/");

        html.ShouldNotContain("Most complete", Case.Insensitive);
        html.ShouldNotContain("completeness", Case.Insensitive);
        html.ShouldNotContain("how much published data", Case.Insensitive);
    }

    private async Task<string> GetHtmlAsync(string url)
    {
        var response = await _factory.CreateClient().GetAsync(new Uri(url, UriKind.Relative), TestContext.Current.CancellationToken);
        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, html);
        return html;
    }
}
