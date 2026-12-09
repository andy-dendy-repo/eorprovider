using System.Net;
using EorProvider.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.IntegrationTests.Features.Admin.ProviderCountries;

/// <summary><c>/{Admin:Path}/providers/{id}/countries</c>. Seed: <see cref="SiteSeed"/> (Alpha: US owned-entity row).</summary>
public sealed class ProviderCountriesPageTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new() { AdminPath = AdminClient.Path, ImportApiKey = AdminClient.Key };
    private AdminClient _admin = null!;
    private int _alphaId;

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(SiteSeed.Providers);
        _alphaId = await _factory.QueryAsync(db => db.Providers.Where(p => p.Slug == "alpha-eor").Select(p => p.Id).SingleAsync());
        _admin = await new AdminClient(_factory).SignedInAsync();
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    [Fact]
    public async Task Get_ListsRowsWithEditLink()
    {
        var html = await _admin.ReadAsync(PageUrl());

        html.ShouldContain("<td>United States (US)</td>", Case.Sensitive);
        html.ShouldContain("<td>owned-entity</td>", Case.Sensitive);
        html.ShouldContain("<td>manual</td>", Case.Sensitive);
        html.ShouldContain($"href=\"{PageUrl()}?edit=US\"", Case.Sensitive);
    }

    [Fact]
    public async Task Get_Edit_PrefillsForm()
    {
        await _factory.QueryAsync(db => db.ProviderCountries.Where(c => c.ProviderId == _alphaId)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.LegalEntityName, "Alpha US Inc").SetProperty(c => c.SourceUrl, "https://alpha.example/us")));

        var html = await _admin.ReadAsync(PageUrl() + "?edit=us");

        html.ShouldContain("<h2 class=\"h5 mt-4\">Edit US</h2>", Case.Sensitive);
        html.ShouldMatch("<option value=\"US\" selected=\"selected\">");
        html.ShouldMatch("<option[^>]*selected=\"selected\"[^>]*value=\"owned-entity\"|<option value=\"owned-entity\" selected=\"selected\">");
        html.ShouldMatch("<input[^>]*value=\"Alpha US Inc\"");
        html.ShouldMatch("<input[^>]*value=\"https://alpha.example/us\"");
    }

    [Fact]
    public async Task Post_Valid_RedirectsWithNoticeAndSaves()
    {
        var response = await _admin.PostFormAsync(PageUrl(), Fields("DE", "partner", "Alpha GmbH"));

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        AdminClient.Location(response).ShouldBe(PageUrl() + "?done=Saved%20DE");
        var row = await _factory.QueryAsync(db => db.ProviderCountries.SingleAsync(c => c.ProviderId == _alphaId && c.CountryCode == "DE"));
        (row.Coverage, row.LegalEntityName, row.SourceItemId).ShouldBe((CountryCoverage.Partner, "Alpha GmbH", (int?)null));
    }

    [Fact]
    public async Task Get_AfterSave_ShowsNotice()
    {
        var html = await _admin.ReadAsync(PageUrl() + "?done=Saved%20DE");

        html.ShouldContain("Saved DE. Public pages show the change now.", Case.Sensitive);
    }

    [Theory]
    [InlineData("", "partner", "code: ")]
    [InlineData("XX", "partner", "code: ")]
    [InlineData("DE", "everywhere", "coverage: ")]
    public async Task Post_Invalid_Returns400WithErrorsAndSavesNothing(string code, string coverage, string error)
    {
        var response = await _admin.PostFormAsync(PageUrl(), Fields(code, coverage, null));

        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, html);
        html.ShouldContain("Nothing was saved.", Case.Sensitive);
        html.ShouldContain(error, Case.Sensitive);
        (await _factory.QueryAsync(db => db.ProviderCountries.CountAsync(c => c.ProviderId == _alphaId))).ShouldBe(1);
    }

    [Fact]
    public async Task Post_Delete_RedirectsAndRemovesRow()
    {
        var response = await _admin.PostFormAsync(PageUrl() + "?handler=Delete", [new("code", "US")], PageUrl());

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        AdminClient.Location(response).ShouldBe(PageUrl() + "?done=Deleted%20US");
        (await _factory.QueryAsync(db => db.ProviderCountries.CountAsync(c => c.ProviderId == _alphaId))).ShouldBe(0);
    }

    [Fact]
    public async Task Post_DeleteMissingRow_Returns404()
    {
        var response = await _admin.PostFormAsync(PageUrl() + "?handler=Delete", [new("code", "DE")], PageUrl());

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private string PageUrl() => _admin.Url($"providers/{_alphaId}/countries");

    private static List<KeyValuePair<string, string>> Fields(string code, string coverage, string? legalEntityName) =>
    [
        new("Code", code),
        new("Form.Coverage", coverage),
        new("Form.LegalEntityName", legalEntityName ?? string.Empty),
        new("Form.SourceUrl", string.Empty),
        new("Form.VerifiedOn", string.Empty),
    ];
}
