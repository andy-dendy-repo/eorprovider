using System.Net;
using System.Text.RegularExpressions;
using EorProvider.Api.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.IntegrationTests.Features.Admin.ProviderServices;

/// <summary>
/// Services tab <c>/{Admin:Path}/providers/{id}/services</c>: one checkbox per service; Save replaces the set (PRG with a notice);
/// an unknown slug answers 400 with the posted checks. Seed: <see cref="SiteSeed"/> (Alpha offers EOR only).
/// </summary>
public sealed class ProviderServicesPageTests : IAsyncLifetime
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

    private string TabUrl => _admin.Url($"providers/{_alphaId}/services");

    [Fact]
    public async Task Get_RendersEveryServiceCheckboxInSortOrder()
    {
        var html = await _admin.ReadAsync(TabUrl);

        Regex.Matches(html, "<input[^>]*id=\"service-([a-z-]+)\"[^>]*name=\"Input.Services\"[^>]*value=\"([a-z-]+)\"")
            .Select(m => (m.Groups[1].Value, m.Groups[2].Value))
            .ShouldBe(ServiceSeed.Slugs.Select(slug => (slug, slug)));
    }

    [Fact]
    public async Task Get_LabelsCheckboxesWithNames()
    {
        var html = System.Net.WebUtility.HtmlDecode(await _admin.ReadAsync(TabUrl));

        foreach (var row in ServiceSeed.All)
        {
            html.ShouldContain($"<label class=\"form-check-label\" for=\"service-{row.Slug}\">{row.Name}</label>", Case.Sensitive);
        }
    }

    [Fact]
    public async Task Get_ChecksStoredServicesOnly()
    {
        var html = await _admin.ReadAsync(TabUrl);

        Regex.IsMatch(html, "id=\"service-employer-of-record\"[^>]*checked=\"checked\"").ShouldBeTrue("EOR service is not checked");
        Regex.IsMatch(html, "id=\"service-peo\"[^>]*checked").ShouldBeFalse("PEO service is checked");
        html.ShouldContain($"aria-current=\"page\" href=\"{TabUrl}\"", Case.Sensitive);
    }

    [Fact]
    public async Task Get_Unknown_Returns404() =>
        (await _admin.GetAsync(_admin.Url("providers/999999/services"))).StatusCode.ShouldBe(HttpStatusCode.NotFound);

    [Fact]
    public async Task Post_Valid_ReplacesSetAndRedirectsWithNotice()
    {
        var response = await PostAsync(("Input.Services", "compliance"), ("Input.Services", "GlobalPayroll"), ("Input.Services", "global-payroll"));

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        AdminClient.Location(response).ShouldBe(TabUrl + "?notice=saved");
        (await SlugsAsync()).ShouldBe(["global-payroll", "compliance"]);
        (await _admin.ReadAsync(AdminClient.Location(response))).ShouldContain("Saved. Public pages show the change now.");
    }

    [Fact]
    public async Task Post_NothingChecked_RemovesAll()
    {
        (await PostAsync()).StatusCode.ShouldBe(HttpStatusCode.Redirect);

        (await SlugsAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task Post_AfterListingWasCached_ListingShowsNewNames()
    {
        var client = _factory.CreateClient();
        AlphaChips(await client.GetStringAsync(new Uri("/", UriKind.Relative), TestContext.Current.CancellationToken)).ShouldBe(["Employer of Record"]);

        await PostAsync(("Input.Services", "peo"));

        AlphaChips(await client.GetStringAsync(new Uri("/", UriKind.Relative), TestContext.Current.CancellationToken)).ShouldBe(["PEO"]);
    }

    /// <summary>Service chip texts in Alpha's row of the listing table.</summary>
    private static List<string> AlphaChips(string html)
    {
        var row = Regex.Match(html, "href=\"/providers/alpha-eor\".*?</tr>", RegexOptions.Singleline);
        row.Success.ShouldBeTrue("no Alpha row");
        return Regex.Matches(row.Value, "<span class=\"chip\">([^<]*)</span>").Select(m => m.Groups[1].Value).ToList();
    }

    [Fact]
    public async Task Post_UnknownService_Returns400WithPostedChecksAndKeepsStored()
    {
        var response = await PostAsync(("Input.Services", "global-payroll"), ("Input.Services", "payroll"));

        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, html);
        html.ShouldContain("Fix the errors below; nothing was saved.");
        html.ShouldContain("Use one of: employer-of-record, ");
        Regex.IsMatch(html, "id=\"service-global-payroll\"[^>]*checked=\"checked\"").ShouldBeTrue("posted service is not re-checked");
        Regex.IsMatch(html, "id=\"service-employer-of-record\"[^>]*checked").ShouldBeFalse("stored service is checked");
        (await SlugsAsync()).ShouldBe(["employer-of-record"]);
    }

    [Fact]
    public async Task Get_Anonymous_RedirectsToLogin()
    {
        var anonymous = new AdminClient(_factory);

        var response = await anonymous.GetAsync(TabUrl);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        AdminClient.Location(response).ShouldStartWith(anonymous.Url("login"), Case.Sensitive);
    }

    private Task<HttpResponseMessage> PostAsync(params (string Key, string Value)[] fields) =>
        _admin.PostFormAsync(TabUrl, fields.Select(f => new KeyValuePair<string, string>(f.Key, f.Value)));

    private Task<List<string>> SlugsAsync() =>
        _factory.QueryAsync(db => db.ProviderServices.Where(ps => ps.ProviderId == _alphaId)
            .OrderBy(ps => ps.Service!.SortOrder).Select(ps => ps.Service!.Slug).ToListAsync());
}
