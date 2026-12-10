using System.Net.Http.Json;
using System.Text.Json;
using EorProvider.Api.Domain;
using EorProvider.Api.Features.Providers.ListProviders;
using ModelContextProtocol.Client;

namespace EorProvider.IntegrationTests.Features.Providers;

/// <summary>
/// MCP tools <c>search_eor_providers</c> and <c>list_eor_countries</c> over /mcp. Seed: <see cref="SiteSeed"/> plus
/// Beta covering DE (partner) and GB (own entity), so Alpha covers US (own entity). Editor order: Thin 1, Beta 2, Alpha and
/// Legacy unset, so the public order (Thin, Beta, Alpha, Legacy) differs from name order.
/// </summary>
public sealed class ListProvidersToolTests : IAsyncLifetime
{
    private const string Search = "search_eor_providers";

    private readonly ApiFactory _factory = new();
    private McpClient _client = null!;

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(SiteSeed.Providers);
        await _factory.SeedAsync(db =>
        {
            var beta = db.Providers.Single(p => p.Slug == "beta-eor");
            db.ProviderCountries.AddRange(
                new ProviderCountry { ProviderId = beta.Id, CountryCode = "DE", Coverage = CountryCoverage.Partner },
                new ProviderCountry { ProviderId = beta.Id, CountryCode = "GB", Coverage = CountryCoverage.OwnedEntity });
            beta.SortOrder = 2;
            db.Providers.Single(p => p.Slug == "thin-co").SortOrder = 1;
        });
        _client = await Mcp.ConnectAsync(_factory);
    }

    public async ValueTask DisposeAsync()
    {
        await _client.DisposeAsync();
        await _factory.DisposeAsync();
    }

    // ---- search_eor_providers: same results as GET /api/providers ----

    /// <summary>Tool arguments (JSON) and the equivalent JSON API query string (pageSize 20 is the tool's default).</summary>
    public static TheoryData<string, string> EquivalentQueries() => new()
    {
        { "{}", "pageSize=20" },
        { """{"services":["Eor"],"hasPrice":true}""", "service=Eor&hasPrice=true&pageSize=20" },
        { """{"countries":["US"],"ownedEntity":true}""", "country=US&ownedEntity=true&pageSize=20" },
        { """{"countries":["DE","GB"]}""", "country=DE,GB&pageSize=20" },
        { """{"countries":["DE"],"ownedEntity":true}""", "country=DE&ownedEntity=true&pageSize=20" },
        { """{"text":"alpha global"}""", "q=alpha%20global&pageSize=20" },
        { """{"minPrice":400,"maxPrice":700}""", "minPrice=400&maxPrice=700&pageSize=20" },
        { """{"entityModels":["Partner","OwnedEntities"]}""", "entityModel=Partner,OwnedEntities&pageSize=20" },
        { """{"hasPrice":false}""", "hasPrice=false&pageSize=20" },
        { """{"minCountries":120}""", "minCountries=120&pageSize=20" },
        { """{"page":2,"pageSize":1}""", "page=2&pageSize=1" },
    };

    [Theory]
    [MemberData(nameof(EquivalentQueries))]
    public async Task Search_Filters_MatchJsonApi(string arguments, string query)
    {
        var api = await (await _factory.CreateClient().GetAsync(new Uri($"/api/providers?{query}", UriKind.Relative), TestContext.Current.CancellationToken))
            .Content.ReadFromJsonAsync<ProviderListResponse>(TestContext.Current.CancellationToken);
        api.ShouldNotBeNull();

        var result = Mcp.Structured(await Mcp.CallAsync(_client, Search, Arguments(arguments)));

        result.GetProperty("total").GetInt32().ShouldBe(api.Total);
        result.GetProperty("page").GetInt32().ShouldBe(api.Page);
        result.GetProperty("pageSize").GetInt32().ShouldBe(api.PageSize);
        Items(result).Select(i => (Slug: Str(i, "slug"), Name: Str(i, "name")))
            .ShouldBe(api.Items.Select(i => ((string?)i.Slug, (string?)i.Name)));
    }

    [Fact]
    public async Task Search_Filters_FindsExpectedProviders()
    {
        // Guard: the equivalence theory is not comparing two empty lists.
        var result = Mcp.Structured(await Mcp.CallAsync(_client, Search, Arguments("""{"services":["Eor"],"hasPrice":true}""")));

        Items(result).Select(i => Str(i, "name")).ShouldBe(["Beta EOR", "Alpha EOR", "Legacy EOR"]);
        result.GetProperty("total").GetInt32().ShouldBe(3);
    }

    [Fact]
    public async Task Search_NoPageSize_DefaultsTo20()
    {
        var result = Mcp.Structured(await Mcp.CallAsync(_client, Search));

        result.GetProperty("pageSize").GetInt32().ShouldBe(ListProvidersTool.DefaultPageSize);
        result.GetProperty("page").GetInt32().ShouldBe(1);
        result.GetProperty("total").GetInt32().ShouldBe(4);
    }

    [Fact]
    public async Task Search_NoArguments_OrdersBySortOrderWithUnsetLastByName()
    {
        var result = Mcp.Structured(await Mcp.CallAsync(_client, Search));

        Items(result).Select(i => Str(i, "name")).ShouldBe(["Thin Co", "Beta EOR", "Alpha EOR", "Legacy EOR"]);
    }

    [Fact]
    public async Task Search_SameSortOrder_BreaksTieByName()
    {
        await _factory.SeedAsync(db => db.Providers.Add(new Provider { Name = "Aaa EOR", Slug = "aaa-eor", SortOrder = 2 }));

        var result = Mcp.Structured(await Mcp.CallAsync(_client, Search));

        Items(result).Select(i => Str(i, "name")).ShouldBe(["Thin Co", "Aaa EOR", "Beta EOR", "Alpha EOR", "Legacy EOR"]);
    }

    [Theory]
    [InlineData("name")]
    [InlineData("-price")]
    [InlineData("-completeness")]
    [InlineData("sources")]
    [InlineData("rating")]
    public async Task Search_SortArgument_IsIgnored(string sort)
    {
        var result = Mcp.Structured(await Mcp.CallAsync(_client, Search, Arguments($$"""{"sort":"{{sort}}"}""")));

        Items(result).Select(i => Str(i, "name")).ShouldBe(["Thin Co", "Beta EOR", "Alpha EOR", "Legacy EOR"]);
    }

    [Fact]
    public async Task Search_ItemWithSortOrder_HasNoSortOrderProperty()
    {
        var thin = Items(Mcp.Structured(await Mcp.CallAsync(_client, Search, Arguments("""{"text":"thin"}""")))).ShouldHaveSingleItem();

        thin.EnumerateObject().Select(p => p.Name).ShouldNotContain("sortOrder");
    }

    [Fact]
    public async Task Search_Result_TextContentHasNoSortOrder()
    {
        var result = await Mcp.CallAsync(_client, Search);

        result.Content.OfType<ModelContextProtocol.Protocol.TextContentBlock>().ShouldHaveSingleItem().Text
            .ShouldNotContain("sortOrder", Case.Insensitive);
    }

    [Fact]
    public async Task Search_ProviderWithDirectoryListing_ItemHasNoSourceCount()
    {
        await _factory.SeedAsync(db =>
        {
            var source = new Source { Key = "besteor", Name = "Best EOR", BaseUrl = "https://besteor.example" };
            db.SourceItems.Add(new SourceItem
            {
                Source = source,
                ProviderId = db.Providers.Single(p => p.Slug == "alpha-eor").Id,
                Url = "https://besteor.example/alpha",
                ContentHash = new string('a', 64),
            });
        });

        var alpha = Items(Mcp.Structured(await Mcp.CallAsync(_client, Search, Arguments("""{"text":"alpha"}""")))).ShouldHaveSingleItem();

        var names = alpha.EnumerateObject().Select(p => p.Name).ToList();
        names.ShouldNotContain("sourceCount");
        names.ShouldNotContain("completeness");
    }

    [Fact]
    public async Task Search_ItemWithSlug_HasAbsolutePageUrl()
    {
        var alpha = Items(Mcp.Structured(await Mcp.CallAsync(_client, Search, Arguments("""{"text":"alpha"}""")))).ShouldHaveSingleItem();

        Str(alpha, "slug").ShouldBe("alpha-eor");
        Str(alpha, "pageUrl").ShouldBe("https://eorprovider.com/providers/alpha-eor");
    }

    [Fact]
    public async Task Search_EveryItemWithSlug_HasItsPageUrl()
    {
        var items = Items(Mcp.Structured(await Mcp.CallAsync(_client, Search)));

        items.Where(i => Str(i, "slug") is not null)
            .ShouldAllBe(i => Str(i, "pageUrl") == "https://eorprovider.com/providers/" + Str(i, "slug"));
    }

    [Fact]
    public async Task Search_ItemWithoutSlug_HasNoPageUrl()
    {
        var legacy = Items(Mcp.Structured(await Mcp.CallAsync(_client, Search, Arguments("""{"text":"legacy"}""")))).ShouldHaveSingleItem();

        Str(legacy, "slug").ShouldBeNull();
        Str(legacy, "pageUrl").ShouldBeNull();
    }

    [Fact]
    public async Task Search_Item_EnumsAreNamesServicesAreSlugsAndUnpublishedValuesNull()
    {
        var items = Items(Mcp.Structured(await Mcp.CallAsync(_client, Search)));
        var alpha = items.Single(i => Str(i, "slug") == "alpha-eor");
        var thin = items.Single(i => Str(i, "slug") == "thin-co");

        Str(alpha, "entityModel").ShouldBe("OwnedEntities");
        alpha.GetProperty("services").EnumerateArray().Select(s => s.GetString()).ShouldBe(["employer-of-record"]);
        alpha.GetProperty("basePriceUsd").GetInt32().ShouldBe(399);
        thin.GetProperty("basePriceUsd").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Fact]
    public async Task Search_Result_HasTextContentForClientsWithoutStructuredOutput()
    {
        var result = await Mcp.CallAsync(_client, Search, Arguments("""{"text":"alpha"}"""));

        result.Content.OfType<ModelContextProtocol.Protocol.TextContentBlock>().ShouldHaveSingleItem().Text
            .ShouldContain("https://eorprovider.com/providers/alpha-eor");
    }

    // ---- search_eor_providers: invalid input is a tool error naming the valid values ----

    [Fact]
    public async Task Search_UnknownService_ErrorListsValidServices()
    {
        var error = Mcp.Error(await Mcp.CallAsync(_client, Search, Arguments("""{"services":["Payroll"]}""")));

        error.ShouldContain("services: Use one or more of: employer-of-record, contractor-of-record, contractor-management, global-payroll, peo, visa-immigration, benefits-administration, background-checks, equipment, relocation, hris, compliance.", Case.Sensitive);
    }

    [Fact]
    public async Task Search_UnknownEntityModel_ErrorListsValidModels()
    {
        var error = Mcp.Error(await Mcp.CallAsync(_client, Search, Arguments("""{"entityModels":["Franchise"]}""")));

        error.ShouldContain("entityModels: Use one or more of: Unknown, OwnedEntities, Partner, Hybrid, Aggregator.", Case.Sensitive);
    }

    [Fact]
    public async Task Search_OwnedEntityWithoutCountries_IsError() =>
        Mcp.Error(await Mcp.CallAsync(_client, Search, Arguments("""{"ownedEntity":true}""")))
            .ShouldContain("ownedEntity:", Case.Sensitive);

    [Fact]
    public async Task Search_PageSizeOverMax_ErrorNamesRange() =>
        Mcp.Error(await Mcp.CallAsync(_client, Search, Arguments("""{"pageSize":500}""")))
            .ShouldContain("pageSize: Use a whole number from 1 to 200.", Case.Sensitive);

    [Fact]
    public async Task Search_InvalidCountryCode_ErrorUsesCountriesParameter() =>
        Mcp.Error(await Mcp.CallAsync(_client, Search, Arguments("""{"countries":["USA"]}""")))
            .ShouldContain("countries: Use ISO 3166-1 alpha-2 codes", Case.Sensitive);

    [Fact]
    public async Task Search_SeveralInvalidArguments_ErrorHasOneLineEach()
    {
        var error = Mcp.Error(await Mcp.CallAsync(_client, Search, Arguments("""{"services":["Payroll"],"pageSize":0}""")));

        error.ShouldContain("Invalid arguments:\n", Case.Sensitive);
        error.ShouldContain("\nservices: ", Case.Sensitive);
        error.ShouldContain("\npageSize: ", Case.Sensitive);
    }

    // ---- list_eor_countries ----

    [Fact]
    public async Task ListCountries_Always_ReturnsCoveredCountriesByName()
    {
        var result = Mcp.Structured(await Mcp.CallAsync(_client, "list_eor_countries"));

        result.EnumerateArray().Select(c => (Str(c, "code"), Str(c, "name"))).ShouldBe(
        [
            ("DE", "Germany"),
            ("GB", "United Kingdom"),
            ("US", "United States"),
        ]);
    }

    [Fact]
    public async Task ListCountries_EmptyDatabase_ReturnsEmptyList()
    {
        await using var empty = new ApiFactory();
        await using var client = await Mcp.ConnectAsync(empty);

        Mcp.Structured(await Mcp.CallAsync(client, "list_eor_countries")).GetArrayLength().ShouldBe(0);
    }

    // ---- helpers ----

    private static Dictionary<string, object?> Arguments(string json) =>
        JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json)!.ToDictionary(p => p.Key, p => (object?)p.Value);

    private static List<JsonElement> Items(JsonElement result) => result.GetProperty("items").EnumerateArray().ToList();

    /// <summary>A string property, null when it is JSON null or absent.</summary>
    private static string? Str(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
