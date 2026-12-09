using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EorProvider.Api.Domain;
using EorProvider.Api.Features.Admin.ListProviders;

namespace EorProvider.IntegrationTests.Features.Admin.ListProviders;

/// <summary>Admin home <c>/{Admin:Path}/</c>: providers by name, search, paging, notices. Seed: <see cref="SiteSeed"/>.</summary>
public sealed partial class ListProvidersPageTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new() { AdminPath = AdminClient.Path, ImportApiKey = AdminClient.Key };
    private AdminClient _admin = null!;

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(SiteSeed.Providers);
        _admin = await new AdminClient(_factory).SignedInAsync();
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    [Fact]
    public async Task Get_Home_ListsEveryProviderSortedByName()
    {
        var html = await _admin.ReadAsync(_admin.Url());

        RowNames(html).ShouldBe(["Alpha EOR", "Beta EOR", "Legacy EOR", "Thin Co"]);
        html.ShouldContain("(4)");
    }

    [Fact]
    public async Task Get_RootWithoutTrailingSlash_Returns200()
    {
        var response = await _admin.GetAsync(_admin.Root);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("beta", "Beta EOR")]
    [InlineData("BETA", "Beta EOR")]
    [InlineData("thin-co", "Thin Co")]
    [InlineData("  legacy ", "Legacy EOR")]
    public async Task Get_Search_FiltersByNameOrSlug(string q, string expected)
    {
        var html = await _admin.ReadAsync(_admin.Url() + "?q=" + Uri.EscapeDataString(q));

        RowNames(html).ShouldBe([expected]);
    }

    [Fact]
    public async Task Get_SearchWithoutMatch_ShowsEmptyState()
    {
        var html = await _admin.ReadAsync(_admin.Url() + "?q=nothing-matches");

        html.ShouldContain("No providers found.");
    }

    [Fact]
    public async Task Get_SearchWithLikeWildcards_MatchesLiterally()
    {
        var html = await _admin.ReadAsync(_admin.Url() + "?q=" + Uri.EscapeDataString("%"));

        html.ShouldContain("No providers found.");
    }

    [Fact]
    public async Task Get_ManyProviders_PagesBy50()
    {
        await _factory.SeedAsync(db => db.Providers.AddRange(Enumerable.Range(1, ListProvidersPageModel.PageSize)
            .Select(i => new Provider { Name = $"Zz Bulk {i:D3}", Slug = $"zz-bulk-{i:D3}" })));

        var first = await _admin.ReadAsync(_admin.Url());
        var second = await _admin.ReadAsync(_admin.Url() + "?p=2");

        RowNames(first).Count.ShouldBe(ListProvidersPageModel.PageSize);
        RowNames(second).ShouldBe(["Zz Bulk 047", "Zz Bulk 048", "Zz Bulk 049", "Zz Bulk 050"]);
        first.ShouldContain($"href=\"{_admin.Url()}?p=2\"", Case.Sensitive);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData("999")]
    public async Task Get_PageOutOfRange_IsClamped(string page)
    {
        var html = await _admin.ReadAsync(_admin.Url() + "?p=" + page);

        RowNames(html).Count.ShouldBe(4);
    }

    [Fact]
    public async Task Get_DirectDbWrite_ShowsImmediately()
    {
        await _admin.ReadAsync(_admin.Url());

        await _factory.SeedAsync(db => db.Providers.Add(new Provider { Name = "Delta Direct", Slug = "delta-direct" }));

        RowNames(await _admin.ReadAsync(_admin.Url())).ShouldContain("Delta Direct");
    }

    [Fact]
    public async Task Get_SavedAndDeletedNotices_AreHtmlEncoded()
    {
        var html = await _admin.ReadAsync(_admin.Url() + "?saved=" + Uri.EscapeDataString("<b>x</b>") + "&deleted=" + Uri.EscapeDataString("<i>y</i>"));

        html.ShouldNotContain("<b>x</b>");
        html.ShouldNotContain("<i>y</i>");
        html.ShouldContain("Deleted &lt;i&gt;y&lt;/i&gt;.");
    }

    [Fact]
    public async Task Get_Home_LinksToEditDeleteAndNew()
    {
        var html = await _admin.ReadAsync(_admin.Url());

        html.ShouldContain($"href=\"{_admin.Url("providers/new")}\"", Case.Sensitive);
        var match = EditLink().Match(html);
        match.Success.ShouldBeTrue();
        var id = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
        html.ShouldContain($"href=\"{_admin.Url($"providers/{id}/delete")}\"", Case.Sensitive);
        (await _admin.GetAsync(_admin.Url($"providers/{id}"))).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private static List<string> RowNames(string html)
    {
        var start = html.IndexOf("<tbody>", StringComparison.Ordinal);
        if (start < 0)
        {
            return [];
        }

        var body = html[start..html.IndexOf("</tbody>", start, StringComparison.Ordinal)];
        return RowName().Matches(body).Select(m => System.Net.WebUtility.HtmlDecode(m.Groups[1].Value)).ToList();
    }

    [GeneratedRegex("<tr>\\s*<td><a href=\"[^\"]*\">([^<]*)</a></td>")]
    private static partial Regex RowName();

    [GeneratedRegex("href=\"/test-admin-path/providers/([0-9]+)\"")]
    private static partial Regex EditLink();
}
