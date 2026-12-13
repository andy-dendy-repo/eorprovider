using System.Net;
using System.Text.Json;
using EorProvider.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.IntegrationTests.Features.Admin.EditProvider;

/// <summary>
/// <c>GET</c>, <c>POST</c> and <c>PUT /api/admin/providers[/{id}]</c>: a provider's core fields, with the same validation as the
/// Core tab. Seed: <see cref="SiteSeed"/>.
/// </summary>
public sealed class EditProviderEndpointTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new() { ImportApiKey = AdminClient.Key };
    private AdminApiClient _api = null!;
    private int _alphaId;

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(SiteSeed.Providers);
        _alphaId = await AdminApiClient.IdAsync(_factory, "alpha-eor");
        _api = new AdminApiClient(_factory);
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    [Fact]
    public async Task Get_Existing_ReturnsCoreFields()
    {
        var body = await AdminApiClient.JsonAsync(await _api.GetAsync($"/{_alphaId}"));

        body.GetProperty("id").GetInt32().ShouldBe(_alphaId);
        body.GetProperty("name").GetString().ShouldBe("Alpha EOR");
        body.GetProperty("slug").GetString().ShouldBe("alpha-eor");
        body.GetProperty("basePriceUsd").GetInt32().ShouldBe(399);
        body.GetProperty("headquartersCountry").GetString().ShouldBe("US");
        body.GetProperty("entityModel").GetString().ShouldBe("OwnedEntities");
        body.GetProperty("isVisible").GetBoolean().ShouldBeTrue();
    }

    [Fact]
    public async Task Get_Unknown_Returns404() =>
        (await _api.GetAsync("/999999")).StatusCode.ShouldBe(HttpStatusCode.NotFound);

    [Fact]
    public async Task Get_Hidden_ReturnsItWithIsVisibleFalse()
    {
        await _factory.QueryAsync(db => db.Providers.Where(p => p.Id == _alphaId).ExecuteUpdateAsync(s => s.SetProperty(p => p.IsVisible, false)));

        var body = await AdminApiClient.JsonAsync(await _api.GetAsync($"/{_alphaId}"));

        body.GetProperty("isVisible").GetBoolean().ShouldBeFalse();
    }

    [Fact]
    public async Task Post_Valid_Returns201WithLocationAndStoresProvider()
    {
        var response = await _api.PostAsync("", Gamma());

        var body = await AdminApiClient.JsonAsync(response, HttpStatusCode.Created);
        var id = body.GetProperty("id").GetInt32();
        response.Headers.Location!.OriginalString.ShouldBe($"/api/admin/providers/{id}");
        body.GetProperty("entityModel").GetString().ShouldBe("Hybrid");
        body.GetProperty("isVisible").GetBoolean().ShouldBeTrue();
        var gamma = await _factory.QueryAsync(db => db.Providers.AsNoTracking().SingleAsync(p => p.Id == id));
        gamma.Name.ShouldBe("Gamma EOR");
        gamma.Slug.ShouldBe("gamma-eor");
        gamma.HeadquartersCountry.ShouldBe("DE");
        gamma.EntityModel.ShouldBe(EntityModel.Hybrid);
        gamma.IsVisible.ShouldBeTrue();
        gamma.UpdatedAt.ShouldBeGreaterThan(DateTimeOffset.UtcNow.AddMinutes(-5));
    }

    [Fact]
    public async Task Post_New_IsListedPublicly()
    {
        await AdminApiClient.JsonAsync(await _api.PostAsync("", Gamma()), HttpStatusCode.Created);

        var response = await _factory.CreateClient().GetAsync(new Uri("/api/providers/gamma-eor", UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    public static TheoryData<string, string, string> InvalidFields() => new()
    {
        { "name", "", "Enter the provider name." },
        { "name", "alpha eor", "Another provider already has this name." },
        { "slug", "", "Enter a slug." },
        { "slug", "Bad Slug", "Use lowercase letters and digits separated by single hyphens, e.g. acme-global." },
        { "slug", "ALPHA-EOR", "Another provider already uses this slug." },
        { "website", "ftp://gamma.example", "Enter an absolute http:// or https:// URL." },
        { "headquartersCountry", "ZZ", "Choose a country from the list (ISO 3166-1 alpha-2 code)." },
        { "entityModel", "Big", "Use one of: Unknown, OwnedEntities, Partner, Hybrid, Aggregator." },
        { "entityModel", "2", "Use one of: Unknown, OwnedEntities, Partner, Hybrid, Aggregator." },
    };

    [Theory]
    [MemberData(nameof(InvalidFields))]
    public async Task Post_InvalidText_Returns400WithFieldError(string field, string value, string message)
    {
        var body = Gamma();
        body[field] = value;

        var errors = await AdminApiClient.ErrorsAsync(await _api.PostAsync("", body));

        errors.Keys.ShouldBe([field]);
        errors[field].ShouldBe([message]);
        (await _factory.QueryAsync(db => db.Providers.IgnoreQueryFilters().CountAsync())).ShouldBe(4);
    }

    [Theory]
    [InlineData("basePriceUsd", -1, "Must be between 0 and 100000.")]
    [InlineData("basePriceUsd", 100001, "Must be between 0 and 100000.")]
    [InlineData("countriesCovered", 301, "Must be between 0 and 300.")]
    [InlineData("ownedEntities", -1, "Must be between 0 and 300.")]
    [InlineData("foundedYear", 1799, "Enter a year between 1800 and")]
    [InlineData("sortOrder", -1, "Must be between 0 and 10000.")]
    [InlineData("sortOrder", 10001, "Must be between 0 and 10000.")]
    public async Task Post_NumberOutOfRange_Returns400WithFieldError(string field, int value, string message)
    {
        var body = Gamma();
        body[field] = value;

        var errors = await AdminApiClient.ErrorsAsync(await _api.PostAsync("", body));

        errors.Keys.ShouldBe([field]);
        errors[field].Single().ShouldStartWith(message);
    }

    [Fact]
    public async Task Post_NullBody_Returns400WithBodyError() =>
        (await AdminApiClient.ErrorsAsync(await _api.PostAsync("", "null"))).Keys.ShouldBe(["body"]);

    [Fact]
    public async Task Post_MalformedJson_Returns400() =>
        (await _api.PostAsync("", "{ \"name\": ")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

    [Fact]
    public async Task Post_LowercaseEnumAndCountry_AreNormalized()
    {
        var body = Gamma();
        body["entityModel"] = "partner";
        body["headquartersCountry"] = "de";
        body["slug"] = " Gamma-EOR ";

        var created = await AdminApiClient.JsonAsync(await _api.PostAsync("", body), HttpStatusCode.Created);

        created.GetProperty("entityModel").GetString().ShouldBe("Partner");
        created.GetProperty("headquartersCountry").GetString().ShouldBe("DE");
        created.GetProperty("slug").GetString().ShouldBe("gamma-eor");
    }

    [Fact]
    public async Task Put_Existing_UpdatesCoreFieldsKeepsFactsAndServicesAndBumpsUpdatedAt()
    {
        var body = Gamma();
        body["name"] = "Alpha EOR";
        body["slug"] = "alpha-eor"; // its own name and slug are not duplicates

        var updated = await AdminApiClient.JsonAsync(await _api.PutAsync($"/{_alphaId}", body));

        updated.GetProperty("basePriceUsd").GetInt32().ShouldBe(450);
        var alpha = await _factory.QueryAsync(db => db.Providers.AsNoTracking()
            .Include(p => p.Prices).Include(p => p.Aliases).Include(p => p.Terms).Include(p => p.Countries).Include(p => p.Services)
            .SingleAsync(p => p.Id == _alphaId));
        alpha.BasePriceUsd.ShouldBe(450);
        alpha.EntityModel.ShouldBe(EntityModel.Hybrid);
        alpha.UpdatedAt.ShouldBeGreaterThan(SiteSeed.AlphaUpdated);
        alpha.Prices.Count.ShouldBe(1);
        alpha.Aliases.Count.ShouldBe(1);
        alpha.Terms.Count.ShouldBe(1);
        alpha.Countries.Count.ShouldBe(1);
        alpha.Services.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Put_Hidden_StaysHidden()
    {
        await _factory.QueryAsync(db => db.Providers.Where(p => p.Id == _alphaId).ExecuteUpdateAsync(s => s.SetProperty(p => p.IsVisible, false)));
        var body = Gamma();
        body["name"] = "Alpha EOR";
        body["slug"] = "alpha-eor";

        var updated = await AdminApiClient.JsonAsync(await _api.PutAsync($"/{_alphaId}", body));

        updated.GetProperty("isVisible").GetBoolean().ShouldBeFalse();
    }

    [Fact]
    public async Task Put_Unknown_Returns404() =>
        (await _api.PutAsync("/999999", Gamma())).StatusCode.ShouldBe(HttpStatusCode.NotFound);

    [Fact]
    public async Task Put_DuplicateSlug_Returns400AndKeepsStoredValues()
    {
        var body = Gamma();
        body["name"] = "Alpha EOR";
        body["slug"] = "beta-eor";

        (await AdminApiClient.ErrorsAsync(await _api.PutAsync($"/{_alphaId}", body))).Keys.ShouldBe(["slug"]);

        (await _factory.QueryAsync(db => db.Providers.Where(p => p.Id == _alphaId).Select(p => p.BasePriceUsd).SingleAsync())).ShouldBe(399);
    }

    [Fact]
    public async Task Put_NameOfHiddenProvider_IsDuplicate()
    {
        await _factory.QueryAsync(db => db.Providers.Where(p => p.Slug == "beta-eor").ExecuteUpdateAsync(s => s.SetProperty(p => p.IsVisible, false)));
        var body = Gamma();
        body["name"] = "Beta EOR";

        (await AdminApiClient.ErrorsAsync(await _api.PostAsync("", body))).Keys.ShouldBe(["name"]);
    }

    // ---- sortOrder ----

    [Fact]
    public async Task Get_Existing_ReturnsSortOrder()
    {
        await SetSortOrderAsync(_alphaId, 42);

        var body = await AdminApiClient.JsonAsync(await _api.GetAsync($"/{_alphaId}"));

        body.GetProperty("sortOrder").GetInt32().ShouldBe(42);
    }

    [Fact]
    public async Task Get_WithoutSortOrder_ReturnsNull() =>
        (await AdminApiClient.JsonAsync(await _api.GetAsync($"/{_alphaId}"))).GetProperty("sortOrder").ValueKind.ShouldBe(JsonValueKind.Null);

    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    [InlineData(10000)]
    public async Task Post_ValidSortOrder_StoresAndReturnsIt(int sortOrder)
    {
        var body = Gamma();
        body["sortOrder"] = sortOrder;

        var created = await AdminApiClient.JsonAsync(await _api.PostAsync("", body), HttpStatusCode.Created);

        created.GetProperty("sortOrder").GetInt32().ShouldBe(sortOrder);
        (await StoredSortOrderAsync(created.GetProperty("id").GetInt32())).ShouldBe(sortOrder);
    }

    [Fact]
    public async Task Post_NullSortOrder_StoresNull()
    {
        var body = Gamma();
        body["sortOrder"] = null;

        var created = await AdminApiClient.JsonAsync(await _api.PostAsync("", body), HttpStatusCode.Created);

        created.GetProperty("sortOrder").ValueKind.ShouldBe(JsonValueKind.Null);
        (await StoredSortOrderAsync(created.GetProperty("id").GetInt32())).ShouldBeNull();
    }

    [Fact]
    public async Task Post_SortOrderOutOfRange_StoresNothing()
    {
        var body = Gamma();
        body["sortOrder"] = 10001;

        (await AdminApiClient.ErrorsAsync(await _api.PostAsync("", body))).Keys.ShouldBe(["sortOrder"]);

        (await _factory.QueryAsync(db => db.Providers.IgnoreQueryFilters().CountAsync())).ShouldBe(4);
    }

    [Fact]
    public async Task Post_NonIntegerSortOrder_Returns400() =>
        (await _api.PostAsync("", Body(Gamma(), "sortOrder", "first"))).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

    [Fact]
    public async Task Put_SortOrder_GetReturnsTheNewValue()
    {
        var body = AlphaBody();
        body["sortOrder"] = 3;

        var updated = await AdminApiClient.JsonAsync(await _api.PutAsync($"/{_alphaId}", body));
        var read = await AdminApiClient.JsonAsync(await _api.GetAsync($"/{_alphaId}"));

        updated.GetProperty("sortOrder").GetInt32().ShouldBe(3);
        read.GetProperty("sortOrder").GetInt32().ShouldBe(3);
        (await StoredSortOrderAsync(_alphaId)).ShouldBe(3);
    }

    [Fact]
    public async Task Put_NullSortOrder_ClearsIt()
    {
        await SetSortOrderAsync(_alphaId, 5);
        var body = AlphaBody();
        body["sortOrder"] = null;

        var updated = await AdminApiClient.JsonAsync(await _api.PutAsync($"/{_alphaId}", body));

        updated.GetProperty("sortOrder").ValueKind.ShouldBe(JsonValueKind.Null);
        (await StoredSortOrderAsync(_alphaId)).ShouldBeNull();
    }

    [Fact]
    public async Task Put_WithoutSortOrderProperty_ClearsItAsFullReplace()
    {
        await SetSortOrderAsync(_alphaId, 5);

        await AdminApiClient.JsonAsync(await _api.PutAsync($"/{_alphaId}", AlphaBody()));

        (await StoredSortOrderAsync(_alphaId)).ShouldBeNull();
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(10001)]
    public async Task Put_SortOrderOutOfRange_Returns400KeyedSortOrderAndKeepsStoredValue(int sortOrder)
    {
        await SetSortOrderAsync(_alphaId, 5);
        var body = AlphaBody();
        body["sortOrder"] = sortOrder;

        var errors = await AdminApiClient.ErrorsAsync(await _api.PutAsync($"/{_alphaId}", body));

        errors.Keys.ShouldBe(["sortOrder"]);
        errors["sortOrder"].ShouldBe(["Must be between 0 and 10000."]);
        (await StoredSortOrderAsync(_alphaId)).ShouldBe(5);
    }

    [Fact]
    public async Task Put_SortOrder_ReordersCachedPublicListing()
    {
        var thinId = await AdminApiClient.IdAsync(_factory, "thin-co");
        (await ListingProviderNamesAsync())[0].ShouldBe("Alpha EOR"); // caches "/" before the change
        var body = Gamma();
        body["name"] = "Thin Co";
        body["slug"] = "thin-co";
        body["sortOrder"] = 1;

        await AdminApiClient.JsonAsync(await _api.PutAsync($"/{thinId}", body));

        (await ListingProviderNamesAsync())[0].ShouldBe("Thin Co");
        var api = await _factory.CreateClient().GetStringAsync(new Uri("/api/providers", UriKind.Relative), TestContext.Current.CancellationToken);
        using var list = JsonDocument.Parse(api);
        list.RootElement.GetProperty("items")[0].GetProperty("name").GetString().ShouldBe("Thin Co");
    }

    [Fact]
    public async Task Put_SortOrder_IsNotInPublicProviderJsonOrPage()
    {
        var body = AlphaBody();
        body["sortOrder"] = 8317;
        await AdminApiClient.JsonAsync(await _api.PutAsync($"/{_alphaId}", body));
        var client = _factory.CreateClient();
        var ct = TestContext.Current.CancellationToken;

        var json = await client.GetStringAsync(new Uri("/api/providers/alpha-eor", UriKind.Relative), ct);
        var page = await client.GetStringAsync(new Uri("/providers/alpha-eor", UriKind.Relative), ct);

        json.ShouldNotContain("sortOrder", Case.Insensitive);
        json.ShouldNotContain("8317", Case.Sensitive);
        page.ShouldNotContain("8317", Case.Sensitive);
        page.ShouldNotContain("sort order", Case.Insensitive);
    }

    private async Task<List<string>> ListingProviderNamesAsync()
    {
        var html = await _factory.CreateClient().GetStringAsync(new Uri("/", UriKind.Relative), TestContext.Current.CancellationToken);
        return Html.CellTexts(html, "Provider").Select(t => t[2..]).ToList(); // drop the monogram letter
    }

    private Task<int> SetSortOrderAsync(int id, int? sortOrder) =>
        _factory.QueryAsync(db => db.Providers.IgnoreQueryFilters().Where(p => p.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.SortOrder, sortOrder)));

    private Task<int?> StoredSortOrderAsync(int id) =>
        _factory.QueryAsync(db => db.Providers.IgnoreQueryFilters().Where(p => p.Id == id).Select(p => p.SortOrder).SingleAsync());

    // ---- description ----

    [Fact]
    public async Task Put_Description_StoresNormalizedAndGetReturnsIt()
    {
        await AdminApiClient.JsonAsync(await _api.PutAsync($"/{_alphaId}", Body(AlphaBody(), "description", "One.\r\n\r\n\r\nTwo.  ")));

        var body = await AdminApiClient.JsonAsync(await _api.GetAsync($"/{_alphaId}"));

        body.GetProperty("description").GetString().ShouldBe("One.\n\nTwo.");
    }

    [Fact]
    public async Task Put_WithoutDescriptionProperty_ClearsItAsFullReplace()
    {
        await _factory.QueryAsync(db => db.Providers.Where(p => p.Id == _alphaId).ExecuteUpdateAsync(s => s.SetProperty(p => p.Description, "Old.")));

        await AdminApiClient.JsonAsync(await _api.PutAsync($"/{_alphaId}", AlphaBody()));

        (await _factory.QueryAsync(db => db.Providers.Where(p => p.Id == _alphaId).Select(p => p.Description).SingleAsync())).ShouldBeNull();
    }

    [Fact]
    public async Task Post_DescriptionOverMaxLength_Returns400KeyedDescription()
    {
        var errors = await AdminApiClient.ErrorsAsync(await _api.PostAsync("", Body(Gamma(), "description", new string('a', 2001))));

        errors["description"].ShouldBe(["At most 2000 characters."]);
        (await _factory.QueryAsync(db => db.Providers.CountAsync())).ShouldBe(4);
    }

    [Fact]
    public async Task Get_WithBearerKey_Returns200()
    {
        var http = _factory.CreateClient();
        http.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", AdminClient.Key);

        var response = await http.GetAsync(new Uri(AdminApiClient.Url($"/{_alphaId}"), UriKind.Relative), TestContext.Current.CancellationToken);

        (await AdminApiClient.JsonAsync(response)).GetProperty("slug").GetString().ShouldBe("alpha-eor");
    }

    /// <summary>A valid body for Alpha (its own name and slug), without <c>sortOrder</c>.</summary>
    private static Dictionary<string, object?> AlphaBody()
    {
        var body = Gamma();
        body["name"] = "Alpha EOR";
        body["slug"] = "alpha-eor";
        return body;
    }

    private static Dictionary<string, object?> Body(Dictionary<string, object?> body, string key, object? value)
    {
        body[key] = value;
        return body;
    }

    /// <summary>A valid provider body (Gamma EOR).</summary>
    private static Dictionary<string, object?> Gamma() => new()
    {
        ["name"] = "Gamma EOR",
        ["slug"] = "gamma-eor",
        ["website"] = "https://gamma.example",
        ["basePriceUsd"] = 450,
        ["countriesCovered"] = 80,
        ["foundedYear"] = 2019,
        ["headquartersCountry"] = "DE",
        ["entityModel"] = "Hybrid",
        ["ownedEntities"] = 12,
    };
}
