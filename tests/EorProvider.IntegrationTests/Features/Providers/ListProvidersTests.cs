using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using EorProvider.Api.Domain;
using EorProvider.Api.Features.Providers.ListProviders;
using EorProvider.Api.Infrastructure.Database;
using Microsoft.AspNetCore.Http;

namespace EorProvider.IntegrationTests.Features.Providers;

/// <summary>
/// Seed: Alpha (399, 100 countries, 2012, OwnedEntities, global-payroll+eor (inserted in that order), US owned + DE partner, alias "alpha global", 1 source item),
/// Beta (599, 150, 2019, Partner, eor+contractor-of-record, US partner + DE/GB owned, 3 source items),
/// Gamma Payroll (no price/countries/founded, Hybrid, global-payroll, GB partner, alias "gamma hr", 3 published + 2 NotPublished terms,
/// 1 rating, 0 source items).
/// Completeness (default sort <c>-completeness</c>): Alpha 6 (all six fields), Gamma 5 (entity model + 3 terms + 1 rating), Beta 4.
/// Gamma would be first if NotPublished terms counted, and tie with Beta (Beta first by name) if ratings did not.
/// </summary>
public sealed class ListProvidersTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new();

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(db =>
        {
            var alpha = new Provider
            {
                Name = "Alpha EOR",
                Slug = "alpha-eor",
                Website = "https://alpha.example",
                BasePriceUsd = 399,
                CountriesCovered = 100,
                FoundedYear = 2012,
                HeadquartersCountry = "US",
                EntityModel = EntityModel.OwnedEntities,
                Services = [new() { ServiceId = ServiceSeed.Id("global-payroll") }, new() { ServiceId = ServiceSeed.Id("employer-of-record") }],
                OwnedEntities = 50,
                UpdatedAt = new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero),
                Aliases = [new ProviderAlias { Alias = "alpha global" }],
                Countries =
                [
                    new ProviderCountry { CountryCode = "US", Coverage = CountryCoverage.OwnedEntity },
                    new ProviderCountry { CountryCode = "DE", Coverage = CountryCoverage.Partner },
                ],
            };
            var beta = new Provider
            {
                Name = "Beta EOR",
                Website = "https://beta.example",
                BasePriceUsd = 599,
                CountriesCovered = 150,
                FoundedYear = 2019,
                EntityModel = EntityModel.Partner,
                Services = [new() { ServiceId = ServiceSeed.Id("employer-of-record") }, new() { ServiceId = ServiceSeed.Id("contractor-of-record") }],
                Countries =
                [
                    new ProviderCountry { CountryCode = "US", Coverage = CountryCoverage.Partner },
                    new ProviderCountry { CountryCode = "DE", Coverage = CountryCoverage.OwnedEntity },
                    new ProviderCountry { CountryCode = "GB", Coverage = CountryCoverage.OwnedEntity },
                ],
            };
            var gamma = new Provider
            {
                Name = "Gamma Payroll",
                EntityModel = EntityModel.Hybrid,
                Services = [new() { ServiceId = ServiceSeed.Id("global-payroll") }],
                Aliases = [new ProviderAlias { Alias = "gamma hr" }],
                Countries = [new ProviderCountry { CountryCode = "GB", Coverage = CountryCoverage.Partner }],
                Terms =
                [
                    new ProviderTerm { Kind = TermKind.Deposit, Status = TermStatus.Charged, Text = "1 month" },
                    new ProviderTerm { Kind = TermKind.SetupFee, Status = TermStatus.None },
                    new ProviderTerm { Kind = TermKind.VisaSponsorship, Status = TermStatus.Offered },
                    new ProviderTerm { Kind = TermKind.FxMarkup, Status = TermStatus.NotPublished },
                    new ProviderTerm { Kind = TermKind.NoticePeriod, Status = TermStatus.NotPublished },
                ],
                Ratings = [new ProviderRating { Platform = RatingPlatform.G2, Score = 4.5m, ReviewCount = 12 }],
            };
            var source = new Source { Key = "besteor", Name = "Best EOR", BaseUrl = "https://besteor.example" };
            db.Providers.AddRange(beta, alpha, gamma);
            db.Sources.Add(source);
            db.SourceItems.AddRange(
                Item(source, alpha, 1),
                Item(source, beta, 2),
                Item(source, beta, 3),
                Item(source, beta, 4),
                Item(source, null, 5));
        });
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    // ---- envelope and fields ----

    [Fact]
    public async Task List_DefaultSort_ReturnsMostCompleteFirst()
    {
        var list = await GetListAsync("/api/providers");

        Names(list).ShouldBe(["Alpha EOR", "Gamma Payroll", "Beta EOR"]);
    }

    [Fact]
    public async Task List_DefaultSort_MatchesExplicitDescendingCompleteness()
    {
        var byDefault = await GetListAsync("/api/providers");
        var explicitSort = await GetListAsync("/api/providers?sort=-completeness");

        Names(byDefault).ShouldBe(Names(explicitSort));
    }

    [Fact]
    public async Task List_SameCompleteness_BreaksTieByName()
    {
        // Both score 4, like Beta (price, countries, founded, entity model).
        await _factory.SeedAsync(db => db.Providers.AddRange(
            new Provider { Name = "Zeta EOR", BasePriceUsd = 1, CountriesCovered = 1, FoundedYear = 2000, EntityModel = EntityModel.Partner },
            new Provider { Name = "Aardvark EOR", BasePriceUsd = 1, CountriesCovered = 1, FoundedYear = 2000, EntityModel = EntityModel.Partner }));

        var list = await GetListAsync("/api/providers");

        Names(list).ShouldBe(["Alpha EOR", "Gamma Payroll", "Aardvark EOR", "Beta EOR", "Zeta EOR"]);
    }

    [Fact]
    public async Task List_NoParameters_ReturnsDefaultPagingAndTotal()
    {
        var list = await GetListAsync("/api/providers");

        (list.Page, list.PageSize, list.Total).ShouldBe((1, 50, 3));
    }

    [Fact]
    public async Task List_Provider_ReturnsSummaryFields()
    {
        var alpha = (await GetListAsync("/api/providers?q=alpha")).Items.ShouldHaveSingleItem();

        alpha.Slug.ShouldBe("alpha-eor");
        alpha.Website.ShouldBe("https://alpha.example");
        alpha.BasePriceUsd.ShouldBe(399);
        alpha.CountriesCovered.ShouldBe(100);
        alpha.FoundedYear.ShouldBe(2012);
        alpha.HeadquartersCountry.ShouldBe("US");
        alpha.EntityModel.ShouldBe("OwnedEntities");
        alpha.Services.ShouldBe(["employer-of-record", "global-payroll"]);
        alpha.OwnedEntities.ShouldBe(50);
        alpha.UpdatedAt.ShouldBe(new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public async Task List_Json_UsesCamelCaseEnvelopeAndNamedEnums()
    {
        var json = await _factory.CreateClient().GetStringAsync(
            new Uri("/api/providers?q=beta", UriKind.Relative), TestContext.Current.CancellationToken);

        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        root.GetProperty("total").GetInt32().ShouldBe(1);
        root.GetProperty("page").GetInt32().ShouldBe(1);
        root.GetProperty("pageSize").GetInt32().ShouldBe(50);
        var item = root.GetProperty("items").EnumerateArray().ShouldHaveSingleItem();
        item.GetProperty("entityModel").GetString().ShouldBe("Partner");
        item.GetProperty("services").EnumerateArray().Select(s => s.GetString()).ShouldBe(["employer-of-record", "contractor-of-record"]);
    }

    [Fact]
    public async Task List_ProviderWithSourceItems_HasNoSourceOrCompletenessFields()
    {
        var json = await _factory.CreateClient().GetStringAsync(
            new Uri("/api/providers?q=beta", UriKind.Relative), TestContext.Current.CancellationToken);

        using var document = JsonDocument.Parse(json);
        var item = document.RootElement.GetProperty("items").EnumerateArray().ShouldHaveSingleItem();
        var names = item.EnumerateObject().Select(p => p.Name).ToList();
        names.ShouldNotContain("sourceCount");
        names.ShouldNotContain("sources");
        names.ShouldNotContain("completeness");
    }

    // ---- sort ----

    [Theory]
    [InlineData("name", new[] { "Alpha EOR", "Beta EOR", "Gamma Payroll" })]
    [InlineData("-name", new[] { "Gamma Payroll", "Beta EOR", "Alpha EOR" })]
    [InlineData("price", new[] { "Alpha EOR", "Beta EOR", "Gamma Payroll" })]
    [InlineData("-price", new[] { "Beta EOR", "Alpha EOR", "Gamma Payroll" })]
    [InlineData("countries", new[] { "Alpha EOR", "Beta EOR", "Gamma Payroll" })]
    [InlineData("-countries", new[] { "Beta EOR", "Alpha EOR", "Gamma Payroll" })]
    [InlineData("founded", new[] { "Alpha EOR", "Beta EOR", "Gamma Payroll" })]
    [InlineData("-founded", new[] { "Beta EOR", "Alpha EOR", "Gamma Payroll" })]
    [InlineData("completeness", new[] { "Beta EOR", "Gamma Payroll", "Alpha EOR" })]
    [InlineData("-completeness", new[] { "Alpha EOR", "Gamma Payroll", "Beta EOR" })]
    [InlineData("-Completeness", new[] { "Alpha EOR", "Gamma Payroll", "Beta EOR" })]
    [InlineData("-PRICE", new[] { "Beta EOR", "Alpha EOR", "Gamma Payroll" })]
    public async Task List_Sort_OrdersProviders(string sort, string[] expected)
    {
        var list = await GetListAsync($"/api/providers?sort={sort}");

        Names(list).ShouldBe(expected);
    }

    [Theory]
    [InlineData("price")]
    [InlineData("-price")]
    [InlineData("countries")]
    [InlineData("-countries")]
    [InlineData("founded")]
    [InlineData("-founded")]
    public async Task List_ProvidersWithoutValue_AreSortedLastByName(string sort)
    {
        await _factory.SeedAsync(db => db.Providers.Add(new Provider { Name = "Aardvark EOR" }));

        var list = await GetListAsync($"/api/providers?sort={sort}");

        Names(list)[^2..].ShouldBe(["Aardvark EOR", "Gamma Payroll"]);
    }

    // ---- filters ----

    [Theory]
    [InlineData("q=alpha", new[] { "Alpha EOR" })]
    [InlineData("q=EOR", new[] { "Alpha EOR", "Beta EOR" })]
    [InlineData("q=GLOBAL", new[] { "Alpha EOR" })]
    [InlineData("q=%20Gamma%20%20%20HR%20", new[] { "Gamma Payroll" })]
    [InlineData("q=nothing", new string[0])]
    [InlineData("country=US", new[] { "Alpha EOR", "Beta EOR" })]
    [InlineData("country=us,gb", new[] { "Beta EOR" })]
    [InlineData("country=FR", new string[0])]
    [InlineData("country=US&ownedEntity=true", new[] { "Alpha EOR" })]
    [InlineData("country=DE,GB&ownedEntity=true", new[] { "Beta EOR" })]
    [InlineData("country=GB&ownedEntity=false", new[] { "Gamma Payroll", "Beta EOR" })]
    [InlineData("service=GlobalPayroll", new[] { "Alpha EOR", "Gamma Payroll" })]
    [InlineData("service=employer-of-record,globalpayroll", new[] { "Alpha EOR" })]
    [InlineData("service=Peo", new string[0])]
    [InlineData("service=global-payroll", new[] { "Alpha EOR", "Gamma Payroll" })]
    [InlineData("service=employer-of-record&service=global-payroll", new[] { "Alpha EOR" })]
    [InlineData("service=employer-of-record&service=contractor-of-record", new[] { "Beta EOR" })]
    [InlineData("service=EOR&service=Contractor-Of-Record", new[] { "Beta EOR" })]
    [InlineData("service=employer-of-record,ContractorOfRecord", new[] { "Beta EOR" })]
    [InlineData("service=employer-of-record&service=global-payroll,contractor-of-record", new string[0])]
    [InlineData("service=employer-of-record&service=Eor&service=EOR", new[] { "Alpha EOR", "Beta EOR" })]
    [InlineData("service=GlobalPayroll&service=global-payroll", new[] { "Alpha EOR", "Gamma Payroll" })]
    [InlineData("service=hris", new string[0])]
    [InlineData("service=VisaSponsorship", new string[0])]
    [InlineData("service=", new[] { "Alpha EOR", "Gamma Payroll", "Beta EOR" })]
    [InlineData("entityModel=Partner,hybrid", new[] { "Gamma Payroll", "Beta EOR" })]
    [InlineData("minPrice=400", new[] { "Beta EOR" })]
    [InlineData("maxPrice=500", new[] { "Alpha EOR" })]
    [InlineData("minPrice=0", new[] { "Alpha EOR", "Beta EOR" })]
    [InlineData("minPrice=399&maxPrice=599", new[] { "Alpha EOR", "Beta EOR" })]
    [InlineData("hasPrice=true", new[] { "Alpha EOR", "Beta EOR" })]
    [InlineData("hasPrice=false", new[] { "Gamma Payroll" })]
    [InlineData("minCountries=120", new[] { "Beta EOR" })]
    [InlineData("minCountries=0", new[] { "Alpha EOR", "Beta EOR" })]
    public async Task List_Filter_ReturnsMatchingProviders(string query, string[] expected)
    {
        var list = await GetListAsync($"/api/providers?{query}");

        Names(list).ShouldBe(expected);
        list.Total.ShouldBe(expected.Length);
    }

    [Fact]
    public async Task List_CombinedFilters_MustAllMatch()
    {
        var list = await GetListAsync("/api/providers?country=US&service=Eor&maxPrice=500&entityModel=OwnedEntities,Partner");

        Names(list).ShouldBe(["Alpha EOR"]);
    }

    [Fact]
    public async Task List_TextMatchingNameAndAlias_ReturnsProviderOnce()
    {
        var list = await GetListAsync("/api/providers?q=gamma");

        Names(list).ShouldBe(["Gamma Payroll"]);
        list.Total.ShouldBe(1);
    }

    // ---- paging ----

    [Fact]
    public async Task List_SecondPage_ReturnsRemainingItemsAndFullTotal()
    {
        var list = await GetListAsync("/api/providers?pageSize=2&page=2");

        Names(list).ShouldBe(["Beta EOR"]); // default order: Alpha, Gamma, Beta
        (list.Page, list.PageSize, list.Total).ShouldBe((2, 2, 3));
    }

    [Fact]
    public async Task List_PagedFilter_TotalCountsFilteredRows()
    {
        var list = await GetListAsync("/api/providers?country=US&pageSize=1&sort=-price");

        Names(list).ShouldBe(["Beta EOR"]);
        list.Total.ShouldBe(2);
    }

    [Theory]
    [InlineData(5)]
    [InlineData(int.MaxValue)]
    public async Task List_PageBeyondEnd_ReturnsEmptyItemsWithTotal(int page)
    {
        var list = await GetListAsync($"/api/providers?page={page}&pageSize=200");

        list.Items.ShouldBeEmpty();
        list.Total.ShouldBe(3);
    }

    // ---- validation ----

    [Theory]
    [InlineData("sources")]
    [InlineData("-sources")]
    public async Task List_RemovedSourcesSort_Returns400WithSortError(string sort)
    {
        var response = await GetAsync($"/api/providers?sort={sort}");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ErrorsAsync(response)).Keys.ShouldBe(["sort"]);
    }

    [Fact]
    public async Task List_UnknownSort_Returns400()
    {
        var response = await GetAsync("/api/providers?sort=bogus");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData("sort=updated", "sort")]
    [InlineData("country=USA", "country")]
    [InlineData("country=AA,BB,CC,DD,EE,FF,GG,HH,II,JJ,KK", "country")]
    [InlineData("ownedEntity=true", "ownedEntity")]
    [InlineData("country=US&ownedEntity=yes", "ownedEntity")]
    [InlineData("service=None", "service")]
    [InlineData("service=1", "service")]
    [InlineData("service=payroll", "service")]
    [InlineData("service=employer-of-record&service=payroll", "service")]
    [InlineData("service=employer-of-record,payroll", "service")]
    [InlineData("entityModel=1", "entityModel")]
    [InlineData("minPrice=-1", "minPrice")]
    [InlineData("minPrice=500&maxPrice=100", "minPrice")]
    [InlineData("maxPrice=abc", "maxPrice")]
    [InlineData("hasPrice=1", "hasPrice")]
    [InlineData("minCountries=-1", "minCountries")]
    [InlineData("page=0", "page")]
    [InlineData("pageSize=201", "pageSize")]
    [InlineData("pageSize=0", "pageSize")]
    public async Task List_InvalidParameter_Returns400KeyedByParameter(string query, string key)
    {
        var response = await GetAsync($"/api/providers?{query}");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ErrorsAsync(response)).Keys.ShouldBe([key]);
    }

    [Fact]
    public async Task List_UnknownService_ErrorListsServiceSlugs()
    {
        var response = await GetAsync("/api/providers?service=payroll");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ErrorsAsync(response))["service"].ShouldBe(["Use one or more of: " + string.Join(", ", ServiceSeed.Slugs) + "."]);
    }

    [Fact]
    public async Task List_ProviderServices_AreSlugsInSortOrder()
    {
        // Alpha's rows were inserted as global-payroll then eor; eor has the lower SortOrder.
        var alpha = (await GetListAsync("/api/providers?q=alpha")).Items.ShouldHaveSingleItem();

        alpha.Services.ShouldBe(["employer-of-record", "global-payroll"]);
    }

    [Fact]
    public async Task List_ProviderWithoutServices_ReturnsEmptyServices()
    {
        await _factory.SeedAsync(db => db.Providers.Add(new Provider { Name = "Zeta Bare" }));

        var zeta = (await GetListAsync("/api/providers?q=zeta")).Items.ShouldHaveSingleItem();

        zeta.Services.ShouldBeEmpty();
    }

    [Fact]
    public async Task List_TextLongerThan100Chars_Returns400KeyedByQ()
    {
        var response = await GetAsync($"/api/providers?q={new string('a', 101)}");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ErrorsAsync(response)).Keys.ShouldBe(["q"]);
    }

    [Fact]
    public async Task List_SeveralInvalidParameters_Returns400WithEveryKey()
    {
        var response = await GetAsync("/api/providers?country=USA&service=None&sort=updated&page=0&hasPrice=maybe");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ErrorsAsync(response)).Keys.ShouldBe(["country", "service", "sort", "page", "hasPrice"], ignoreOrder: true);
    }

    [Fact]
    public async Task List_InvalidParameter_ReturnsProblemJson()
    {
        var response = await GetAsync("/api/providers?sort=updated");

        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
    }

    // ---- helpers ----

    private static SourceItem Item(Source source, Provider? provider, int n) => new()
    {
        Source = source,
        Provider = provider,
        Url = $"https://besteor.example/item-{n}",
        ContentHash = $"hash-{n}",
    };

    private static string[] Names(ProviderListResponse list) => list.Items.Select(p => p.Name).ToArray();

    private Task<HttpResponseMessage> GetAsync(string url) =>
        _factory.CreateClient().GetAsync(new Uri(url, UriKind.Relative), TestContext.Current.CancellationToken);

    private async Task<ProviderListResponse> GetListAsync(string url)
    {
        var response = await GetAsync(url);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var list = await response.Content.ReadFromJsonAsync<ProviderListResponse>(TestContext.Current.CancellationToken);
        return list.ShouldNotBeNull();
    }

    private static async Task<IDictionary<string, string[]>> ErrorsAsync(HttpResponseMessage response)
    {
        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(TestContext.Current.CancellationToken);
        return problem.ShouldNotBeNull().Errors;
    }
}
