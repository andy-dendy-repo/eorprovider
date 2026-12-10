using System.Net;
using EorProvider.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.IntegrationTests.Features.Admin.ProviderTerms;

/// <summary>Terms tab <c>/{Admin:Path}/providers/{id}/terms</c>: list, upsert (posted <c>kind</c>), delete. Seed: <see cref="SiteSeed"/> (Alpha charges a deposit).</summary>
public sealed class ProviderTermsPageTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new() { AdminPath = AdminClient.Path, ImportApiKey = AdminClient.Key };
    private AdminClient _admin = null!;
    private int _alphaId;

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(SiteSeed.Providers);
        _alphaId = await AdminApiClient.IdAsync(_factory, "alpha-eor");
        _admin = await new AdminClient(_factory).SignedInAsync();
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    private string TabUrl => _admin.Url($"providers/{_alphaId}/terms");

    [Fact]
    public async Task Get_ListsTerms()
    {
        var html = await _admin.ReadAsync(TabUrl);

        html.ShouldContain("One month of salary.");
        html.ShouldContain($"action=\"{TabUrl}?handler=delete&kind=Deposit\"", Case.Sensitive);
    }

    [Fact]
    public async Task PostUpsert_New_AddsAndRedirectsWithNotice()
    {
        var response = await _admin.PostFormAsync($"{TabUrl}?handler=upsert", Term("FxMarkup", "Offered"), TabUrl);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        AdminClient.Location(response).ShouldBe(TabUrl + "?notice=saved");
        var added = await _factory.QueryAsync(db => db.ProviderTerms.AsNoTracking().SingleAsync(t => t.ProviderId == _alphaId && t.Kind == TermKind.FxMarkup));
        added.Status.ShouldBe(TermStatus.Offered);
        added.Text.ShouldBe("Posted text");
        (await _admin.ReadAsync(AdminClient.Location(response))).ShouldContain("Saved. Public pages show the change now.");
    }

    [Fact]
    public async Task PostUpsert_InvalidStatus_Returns400WithPostedValues()
    {
        var response = await _admin.PostFormAsync($"{TabUrl}?handler=upsert", Term("FxMarkup", "Maybe"), TabUrl);

        var html = System.Net.WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, html);
        html.ShouldContain("Use one of: NotPublished, Charged, None, Offered, NotOffered.");
        html.ShouldContain("Posted text");
        (await _factory.QueryAsync(db => db.ProviderTerms.CountAsync(t => t.ProviderId == _alphaId))).ShouldBe(1);
    }

    [Fact]
    public async Task PostDelete_Existing_DeletesAndRedirects()
    {
        var response = await _admin.PostFormAsync($"{TabUrl}?handler=delete&kind=Deposit", [], TabUrl);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        AdminClient.Location(response).ShouldBe(TabUrl + "?notice=deleted");
        (await _factory.QueryAsync(db => db.ProviderTerms.CountAsync(t => t.ProviderId == _alphaId))).ShouldBe(0);
    }

    private static List<KeyValuePair<string, string>> Term(string kind, string status) =>
    [
        new("kind", kind),
        new("Input.Status", status),
        new("Input.Text", "Posted text"),
        new("Input.SourceUrl", "https://alpha.example/terms"),
        new("Input.VerifiedOn", "2026-12-01"),
    ];
}
