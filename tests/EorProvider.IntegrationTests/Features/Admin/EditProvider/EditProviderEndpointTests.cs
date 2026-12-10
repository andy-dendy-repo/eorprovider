using System.Net;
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
