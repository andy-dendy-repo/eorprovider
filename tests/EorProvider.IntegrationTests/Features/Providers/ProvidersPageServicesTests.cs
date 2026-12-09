using System.Net;
using System.Text.RegularExpressions;
using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Database;

namespace EorProvider.IntegrationTests.Features.Providers;

/// <summary>
/// Service checkboxes, hidden legacy filters and the services column of the listing page at <c>/</c>.
/// Seed (before the first request; pages are output-cached): Alpha (global-payroll + eor, OwnedEntities, 399),
/// Beta (peo + eor, Partner, 599), Gamma (no services, Hybrid).
/// </summary>
public sealed partial class ProvidersPageServicesTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new();

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(db => db.Providers.AddRange(
            new Provider
            {
                Name = "Alpha EOR",
                Slug = "alpha-eor",
                BasePriceUsd = 399,
                EntityModel = EntityModel.OwnedEntities,
                Services = [new() { ServiceId = ServiceSeed.Id("global-payroll") }, new() { ServiceId = ServiceSeed.Id("employer-of-record") }],
            },
            new Provider
            {
                Name = "Beta EOR",
                Slug = "beta-eor",
                BasePriceUsd = 599,
                EntityModel = EntityModel.Partner,
                Services = [new() { ServiceId = ServiceSeed.Id("peo") }, new() { ServiceId = ServiceSeed.Id("employer-of-record") }],
            },
            new Provider
            {
                Name = "Gamma Payroll",
                Slug = "gamma-payroll",
                EntityModel = EntityModel.Hybrid,
            }));
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    // ---- service checkboxes ----

    [Fact]
    public async Task Get_NoFilter_ServiceCheckboxesAreUsedServicesInSortOrder()
    {
        var html = await GetHtmlAsync("/");

        ServiceCheckboxIds().Matches(html).Select(m => m.Groups[1].Value).ShouldBe(["employer-of-record", "global-payroll", "peo"]);
    }

    [Fact]
    public async Task Get_NoFilter_ServiceCheckboxesAreLabelledWithNames()
    {
        var html = await GetHtmlAsync("/");

        html.ShouldContain("""<label class="form-check-label" for="f-service-employer-of-record">Employer of Record</label>""", Case.Sensitive);
        html.ShouldContain("""<label class="form-check-label" for="f-service-global-payroll">Global payroll</label>""", Case.Sensitive);
        html.ShouldContain("""<label class="form-check-label" for="f-service-peo">PEO</label>""", Case.Sensitive);
    }

    [Fact]
    public async Task Get_NoFilter_NoServiceIsChecked()
    {
        var html = await GetHtmlAsync("/");

        IsChecked(html, "employer-of-record").ShouldBeFalse();
        IsChecked(html, "global-payroll").ShouldBeFalse();
        IsChecked(html, "peo").ShouldBeFalse();
    }

    [Fact]
    public async Task Get_RepeatedServiceKeys_ChecksThoseCheckboxes()
    {
        var html = await GetHtmlAsync("/?service=employer-of-record&service=global-payroll");

        IsChecked(html, "employer-of-record").ShouldBeTrue();
        IsChecked(html, "global-payroll").ShouldBeTrue();
        IsChecked(html, "peo").ShouldBeFalse();
    }

    [Fact]
    public async Task Get_LegacyAndUpperCaseServiceNames_ChecksMatchingSlugs()
    {
        var html = await GetHtmlAsync("/?service=GlobalPayroll,PEO");

        IsChecked(html, "global-payroll").ShouldBeTrue();
        IsChecked(html, "peo").ShouldBeTrue();
        IsChecked(html, "employer-of-record").ShouldBeFalse();
    }

    [Fact]
    public async Task Get_OldEorSlug_ChecksEmployerOfRecord()
    {
        var html = await GetHtmlAsync("/?service=eor");

        IsChecked(html, "employer-of-record").ShouldBeTrue();
        html.ShouldNotContain("f-service-eor\"");
    }

    [Fact]
    public async Task Get_SelectedServiceNoProviderOffers_IsAddedAsCheckedOption()
    {
        var html = await GetHtmlAsync("/?service=hris");

        ServiceCheckboxIds().Matches(html).Select(m => m.Groups[1].Value).ShouldBe(["employer-of-record", "global-payroll", "peo", "hris"]);
        IsChecked(html, "hris").ShouldBeTrue();
        html.ShouldContain("0 providers match");
    }

    [Fact]
    public async Task Get_ServicesNobodyOffersAndNotSelected_AreNotOptions()
    {
        var html = await GetHtmlAsync("/?service=hris");

        html.ShouldNotContain("f-service-compliance");
        html.ShouldNotContain("f-service-visa-immigration");
    }

    [Fact]
    public async Task Get_SeveralServices_ShowsOnlyProvidersWithAllOfThem()
    {
        var table = Table(await GetHtmlAsync("/?service=employer-of-record&service=peo"));

        table.ShouldContain("/providers/beta-eor");
        table.ShouldNotContain("/providers/alpha-eor");
        table.ShouldNotContain("/providers/gamma-payroll");
    }

    [Fact]
    public async Task Get_UnknownService_Returns400WithServiceError()
    {
        var response = await _factory.CreateClient().GetAsync(new Uri("/?service=payroll", UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        html.ShouldContain("id=\"e-service\"");
        html.ShouldContain("Use one or more of: employer-of-record, contractor-of-record");
        // fieldset and every checkbox point at the error text
        html.Split("aria-describedby=\"e-service\"").Length.ShouldBeGreaterThan(2);
        html.ShouldNotContain("<table");
    }

    // ---- removed controls; entityModel and maxPrice still filter from the URL but are not carried by the form ----

    [Fact]
    public async Task Get_Seeded_HasNoEntityModelSelectOrMaxPriceInput()
    {
        var html = await GetHtmlAsync("/");

        html.ShouldNotContain("id=\"f-entity\"");
        html.ShouldNotContain("id=\"f-max\"");
        html.ShouldNotContain("name=\"entityModel\"");
        html.ShouldNotContain("name=\"maxPrice\"");
    }

    [Fact]
    public async Task Get_EntityModelAndMaxPriceInUrl_NotCarriedByTheForm()
    {
        var html = await GetHtmlAsync("/?entityModel=Partner,Hybrid&maxPrice=700");

        html.ShouldNotContain("name=\"entityModel\"");
        html.ShouldNotContain("name=\"maxPrice\"");
    }

    [Fact]
    public async Task Get_EntityModelAndMaxPriceInUrl_StillFilterRows()
    {
        var table = Table(await GetHtmlAsync("/?entityModel=Partner,Hybrid&maxPrice=700"));

        table.ShouldContain("/providers/beta-eor");
        table.ShouldNotContain("/providers/alpha-eor");
        table.ShouldNotContain("/providers/gamma-payroll"); // no price
    }

    [Fact]
    public async Task Get_InvalidHiddenEntityModel_Returns400NamingTheParameter()
    {
        var response = await _factory.CreateClient().GetAsync(new Uri("/?entityModel=Franchise", UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldContain("<code>entityModel</code>");
    }

    // ---- table ----

    [Fact]
    public async Task Get_Seeded_TableHasNoEntityModelColumn()
    {
        var table = Table(await GetHtmlAsync("/"));

        HeaderCells().Matches(table).Select(m => m.Groups[1].Value.Trim()).ShouldNotContain("Entity model");
        table.ShouldNotContain("Owned entities", Case.Sensitive);
        table.ShouldNotContain(">Partner<", Case.Sensitive);
    }

    [Fact]
    public async Task Get_Seeded_TableHasServicesColumn() =>
        HeaderCells().Matches(Table(await GetHtmlAsync("/"))).Select(m => m.Groups[1].Value.Trim()).ShouldContain("Services");

    [Fact]
    public async Task Get_Seeded_ServicesColumnShowsNamesInSortOrder()
    {
        var html = await GetHtmlAsync("/");

        Chips(Row(html, "alpha-eor")).ShouldBe(["Employer of Record", "Global payroll"]);
        Chips(Row(html, "beta-eor")).ShouldBe(["Employer of Record", "PEO"]);
    }

    [Fact]
    public async Task Get_ProviderWithoutServices_ServicesCellIsDash()
    {
        var row = Row(await GetHtmlAsync("/"), "gamma-payroll");

        Html.CellTexts(row, "Services").ShouldBe(["—"]);
        Chips(row).ShouldBeEmpty();
    }

    // ---- helpers ----

    private static bool IsChecked(string html, string slug)
    {
        var input = Regex.Match(html, $"<input[^>]*id=\"f-service-{Regex.Escape(slug)}\"[^>]*>");
        input.Success.ShouldBeTrue($"no checkbox for {slug}");
        return input.Value.Contains("checked=\"checked\"", StringComparison.Ordinal);
    }

    /// <summary>Service chip texts in the Services cell of one row.</summary>
    private static List<string> Chips(string row)
    {
        var cell = ServicesCell().Match(row);
        cell.Success.ShouldBeTrue("row has no Services cell");
        return Chip().Matches(cell.Groups[1].Value).Select(m => m.Groups[1].Value).ToList();
    }

    private static string Table(string html) =>
        html[html.IndexOf("<table", StringComparison.Ordinal)..html.IndexOf("</table>", StringComparison.Ordinal)];

    private static string Row(string html, string slug)
    {
        var table = Table(html);
        var link = table.IndexOf($"/providers/{slug}\"", StringComparison.Ordinal);
        link.ShouldBeGreaterThan(-1, $"no row for {slug}");
        var start = table.LastIndexOf("<tr", link, StringComparison.Ordinal);
        var end = table.IndexOf("</tr>", link, StringComparison.Ordinal);
        return System.Net.WebUtility.HtmlDecode(table[start..end]);
    }

    private async Task<string> GetHtmlAsync(string url)
    {
        var response = await _factory.CreateClient().GetAsync(new Uri(url, UriKind.Relative), TestContext.Current.CancellationToken);
        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, html);
        return html;
    }

    [GeneratedRegex("<input[^>]*id=\"f-service-([a-z-]+)\"")]
    private static partial Regex ServiceCheckboxIds();

    [GeneratedRegex("<td data-label=\"Services\"[^>]*>(.*?)</td>", RegexOptions.Singleline)]
    private static partial Regex ServicesCell();

    [GeneratedRegex("<span class=\"chip\">([^<]*)</span>")]
    private static partial Regex Chip();

    [GeneratedRegex("<th scope=\"col\"[^>]*>(.*?)</th>", RegexOptions.Singleline)]
    private static partial Regex HeaderCells();
}
