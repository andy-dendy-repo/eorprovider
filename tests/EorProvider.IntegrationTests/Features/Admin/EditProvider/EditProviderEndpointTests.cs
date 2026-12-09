using System.Net;
using EorProvider.Api.Features.Admin.EditProvider;
using EorProvider.IntegrationTests.Features.Import;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.IntegrationTests.Features.Admin.EditProvider;

/// <summary>
/// <c>GET /api/admin/providers/{id}</c>, <c>POST /api/admin/providers</c> and <c>PUT /api/admin/providers/{id}</c>: same validation
/// as the edit page, hidden providers count for uniqueness, PUT never changes visibility. Seed: <see cref="SiteSeed"/>.
/// </summary>
public sealed class EditProviderEndpointTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new() { ImportApiKey = AdminClient.Key };
    private AdminApiClient _api = null!;
    private int _alphaId;
    private int _betaId;

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(SiteSeed.Providers);
        _alphaId = await IdAsync("alpha-eor");
        _betaId = await IdAsync("beta-eor");
        _api = new AdminApiClient(_factory);
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    // ---- GET ----

    [Fact]
    public async Task Get_Known_ReturnsCoreFields()
    {
        var details = await GetAsync(_alphaId);

        details.Id.ShouldBe(_alphaId);
        details.Slug.ShouldBe("alpha-eor");
        details.Name.ShouldBe("Alpha EOR");
        details.Website.ShouldBe("https://alpha.example");
        details.BasePriceUsd.ShouldBe(399);
        details.CountriesCovered.ShouldBe(100);
        details.FoundedYear.ShouldBe(2012);
        details.HeadquartersCountry.ShouldBe("US");
        details.EntityModel.ShouldBe("owned-entities");
        details.Services.ShouldBe(["employer-of-record"]);
        details.IsVisible.ShouldBeTrue();
        details.UpdatedAt.ShouldBe(SiteSeed.AlphaUpdated);
    }

    [Fact]
    public async Task Get_Known_ReturnsFactsWithIdsAndManualFlag()
    {
        var details = await GetAsync(_alphaId);

        var country = details.Countries.ShouldHaveSingleItem();
        country.CountryCode.ShouldBe("US");
        country.Coverage.ShouldBe("owned-entity");
        country.Manual.ShouldBeTrue(); // seeded without a source item
        var price = details.Prices.ShouldHaveSingleItem();
        price.Id.ShouldBeGreaterThan(0);
        (price.Service, price.Status, price.Amount, price.Currency, price.AmountUsd, price.Period, price.Billing)
            .ShouldBe(("eor", "published", 399m, "USD", 399m, "per-employee-month", "monthly"));
        var term = details.Terms.ShouldHaveSingleItem();
        (term.Kind, term.Status, term.Text).ShouldBe(("deposit", "charged", "One month of salary."));
        details.Ratings.ShouldBeEmpty();
        details.Aliases.Select(a => a.Alias).ShouldBe(["alpha global"]);
    }

    [Fact]
    public async Task Get_ImportedProvider_ListsSourcesAndImportedFactsAsNotManual()
    {
        var imported = await ImportItems.PutAsync(
            _factory,
            ImportItems.Item(ImportItems.Provider(
                ratings: [new("G2", 4.5m, 5m, 120, "https://g2.example/deel", ImportItems.Older)])),
            AdminClient.Key);

        var details = await GetAsync(imported.ProviderId!.Value);

        var source = details.Sources.ShouldHaveSingleItem();
        source.SourceKey.ShouldBe("besteor");
        source.Url.ShouldBe("https://besteor.example/deel");
        var rating = details.Ratings.ShouldHaveSingleItem();
        (rating.Platform, rating.Score, rating.Scale, rating.ReviewCount).ShouldBe(("g2", 4.5m, 5m, 120));
        rating.Manual.ShouldBeFalse();
    }

    [Fact]
    public async Task Get_Unknown_Returns404()
    {
        var response = await _api.GetAsync(AdminApiClient.Providers("/999999"));

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    // ---- POST ----

    [Fact]
    public async Task Post_Valid_Returns201WithLocationAndDetails()
    {
        var response = await _api.SendAsync(HttpMethod.Post, AdminApiClient.Providers(), Body());

        var created = await AdminApiClient.ReadAsync<AdminProviderDetails>(response, HttpStatusCode.Created);
        response.Headers.Location.ShouldNotBeNull().OriginalString.ShouldBe($"/api/admin/providers/{created.Id}");
        created.Name.ShouldBe("Acme Global");
        created.Slug.ShouldBe("acme-global");
        created.EntityModel.ShouldBe("hybrid");
        created.Services.ShouldBe(["employer-of-record", "global-payroll"]);
        created.HeadquartersCountry.ShouldBe("DE");
    }

    [Fact]
    public async Task Post_Valid_CreatesVisibleProviderOnPublicApi()
    {
        await _api.SendAsync(HttpMethod.Post, AdminApiClient.Providers(), Body());

        var response = await _factory.CreateClient().GetAsync(new Uri("/api/providers/acme-global", UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Post_Location_ServesTheCreatedProvider()
    {
        var response = await _api.SendAsync(HttpMethod.Post, AdminApiClient.Providers(), Body());

        var fetched = await AdminApiClient.ReadAsync<AdminProviderDetails>(await _api.GetAsync(response.Headers.Location!.OriginalString));

        fetched.Slug.ShouldBe("acme-global");
    }

    [Fact]
    public async Task Post_NormalizesInput()
    {
        var response = await _api.SendAsync(HttpMethod.Post, AdminApiClient.Providers(), Body() with
        {
            Name = "  Acme Global ",
            Slug = " ACME-Global ",
            HeadquartersCountry = "de",
            EntityModel = "Hybrid",
            Services = ["Employer-Of-Record"],
        });

        var created = await AdminApiClient.ReadAsync<AdminProviderDetails>(response, HttpStatusCode.Created);
        (created.Name, created.Slug, created.HeadquartersCountry, created.EntityModel).ShouldBe(("Acme Global", "acme-global", "DE", "hybrid"));
        created.Services.ShouldBe(["employer-of-record"]);
    }

    [Fact]
    public async Task Post_NoEntityModel_DefaultsToUnknown()
    {
        var response = await _api.SendAsync(HttpMethod.Post, AdminApiClient.Providers(), Body() with { EntityModel = null });

        (await AdminApiClient.ReadAsync<AdminProviderDetails>(response, HttpStatusCode.Created)).EntityModel.ShouldBe("unknown");
    }

    public static TheoryData<string, string> InvalidBodies() => new()
    {
        { """{"slug":"acme"}""", "name" },
        { """{"name":"Acme"}""", "slug" },
        { """{"name":"Acme","slug":"Not A Slug!"}""", "slug" },
        { """{"name":"Acme","slug":"acme","website":"ftp://acme.example"}""", "website" },
        { """{"name":"Acme","slug":"acme","foundedYear":1700}""", "foundedYear" },
        { """{"name":"Acme","slug":"acme","basePriceUsd":-1}""", "basePriceUsd" },
        { """{"name":"Acme","slug":"acme","countriesCovered":301}""", "countriesCovered" },
        { """{"name":"Acme","slug":"acme","headquartersCountry":"XX"}""", "headquartersCountry" },
        { """{"name":"Acme","slug":"acme","entityModel":"franchise"}""", "entityModel" },
        { """{"name":"Acme","slug":"acme","services":["teleportation"]}""", "services" },
        { """{"name":"Alpha EOR","slug":"acme"}""", "name" },
        { """{"name":"ALPHA eor","slug":"acme"}""", "name" },
        { """{"name":"Acme","slug":"beta-eor"}""", "slug" },
        { """{"name":"Acme","slug":"acme","basePriceUsd":"cheap"}""", "basePriceUsd" },
    };

    [Theory]
    [MemberData(nameof(InvalidBodies))]
    public async Task Post_Invalid_Returns400WithFieldError(string json, string field)
    {
        var response = await _api.SendJsonTextAsync(HttpMethod.Post, AdminApiClient.Providers(), json);

        (await AdminApiClient.ErrorsAsync(response)).Keys.ShouldContain(field);
    }

    [Fact]
    public async Task Post_Invalid_CreatesNothing()
    {
        await _api.SendJsonTextAsync(HttpMethod.Post, AdminApiClient.Providers(), """{"name":"Acme"}""");

        (await _factory.QueryAsync(db => db.Providers.IgnoreQueryFilters().CountAsync())).ShouldBe(4);
    }

    [Fact]
    public async Task Post_NameOfHiddenProvider_Returns400()
    {
        await HideAsync(_betaId);

        var response = await _api.SendJsonTextAsync(HttpMethod.Post, AdminApiClient.Providers(), """{"name":"Beta EOR","slug":"acme"}""");

        (await AdminApiClient.ErrorsAsync(response)).Keys.ShouldBe(["name"]);
    }

    [Fact]
    public async Task Post_SlugOfHiddenProvider_Returns400()
    {
        await HideAsync(_betaId);

        var response = await _api.SendJsonTextAsync(HttpMethod.Post, AdminApiClient.Providers(), """{"name":"Acme","slug":"beta-eor"}""");

        (await AdminApiClient.ErrorsAsync(response)).Keys.ShouldBe(["slug"]);
    }

    [Fact]
    public async Task Post_MalformedJson_Returns400()
    {
        var response = await _api.SendJsonTextAsync(HttpMethod.Post, AdminApiClient.Providers(), "{ \"name\": ");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Post_EmptyBody_Returns400()
    {
        var response = await _api.SendJsonTextAsync(HttpMethod.Post, AdminApiClient.Providers(), "null");

        (await AdminApiClient.ErrorsAsync(response)).Keys.ShouldBe(["body"]);
    }

    // ---- PUT ----

    [Fact]
    public async Task Put_Valid_Returns200AndReplacesCoreFields()
    {
        var response = await _api.SendAsync(HttpMethod.Put, AdminApiClient.Providers($"/{_betaId}"), Body() with { Name = "Beta Renamed", Slug = "beta-renamed" });

        var updated = await AdminApiClient.ReadAsync<AdminProviderDetails>(response);
        (updated.Id, updated.Name, updated.Slug, updated.BasePriceUsd).ShouldBe((_betaId, "Beta Renamed", "beta-renamed", 650));
        updated.Services.ShouldBe(["employer-of-record", "global-payroll"]);
        (await GetAsync(_betaId)).Name.ShouldBe("Beta Renamed");
    }

    [Fact]
    public async Task Put_OmittedFields_AreCleared()
    {
        var response = await _api.SendJsonTextAsync(HttpMethod.Put, AdminApiClient.Providers($"/{_alphaId}"), """{"name":"Alpha EOR","slug":"alpha-eor"}""");

        var updated = await AdminApiClient.ReadAsync<AdminProviderDetails>(response);
        updated.Website.ShouldBeNull();
        updated.BasePriceUsd.ShouldBeNull();
        updated.Services.ShouldBeEmpty();
        updated.EntityModel.ShouldBe("unknown");
    }

    [Fact]
    public async Task Put_KeepsFacts()
    {
        await _api.SendJsonTextAsync(HttpMethod.Put, AdminApiClient.Providers($"/{_alphaId}"), """{"name":"Alpha EOR","slug":"alpha-eor"}""");

        var details = await GetAsync(_alphaId);
        details.Prices.Count.ShouldBe(1);
        details.Terms.Count.ShouldBe(1);
        details.Countries.Count.ShouldBe(1);
        details.Aliases.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Put_HiddenProvider_StaysHidden()
    {
        await HideAsync(_betaId);

        var response = await _api.SendAsync(HttpMethod.Put, AdminApiClient.Providers($"/{_betaId}"), Body() with { Name = "Beta EOR", Slug = "beta-eor" });

        (await AdminApiClient.ReadAsync<AdminProviderDetails>(response)).IsVisible.ShouldBeFalse();
    }

    [Fact]
    public async Task Put_IsVisibleInBody_IsIgnored()
    {
        await HideAsync(_betaId);

        var response = await _api.SendJsonTextAsync(
            HttpMethod.Put, AdminApiClient.Providers($"/{_betaId}"), """{"name":"Beta EOR","slug":"beta-eor","isVisible":true}""");

        (await AdminApiClient.ReadAsync<AdminProviderDetails>(response)).IsVisible.ShouldBeFalse();
    }

    [Fact]
    public async Task Put_OwnNameAndSlug_IsNotAConflict()
    {
        var response = await _api.SendAsync(HttpMethod.Put, AdminApiClient.Providers($"/{_betaId}"), Body() with { Name = "BETA EOR", Slug = "beta-eor" });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Put_SlugOfOtherProvider_Returns400()
    {
        var response = await _api.SendAsync(HttpMethod.Put, AdminApiClient.Providers($"/{_betaId}"), Body() with { Name = "Beta EOR", Slug = "alpha-eor" });

        (await AdminApiClient.ErrorsAsync(response)).Keys.ShouldBe(["slug"]);
    }

    [Fact]
    public async Task Put_Unknown_Returns404()
    {
        var response = await _api.SendAsync(HttpMethod.Put, AdminApiClient.Providers("/999999"), Body());

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Put_Valid_SetsUpdatedAt()
    {
        await _api.SendAsync(HttpMethod.Put, AdminApiClient.Providers($"/{_betaId}"), Body() with { Name = "Beta EOR", Slug = "beta-eor" });

        (await GetAsync(_betaId)).UpdatedAt.ShouldBeGreaterThan(SiteSeed.BetaUpdated);
    }

    [Fact]
    public async Task Put_Valid_PublicPageShowsChangeAtOnce()
    {
        var client = _factory.CreateClient();
        (await client.GetStringAsync(new Uri("/", UriKind.Relative), TestContext.Current.CancellationToken)).ShouldContain("Beta EOR"); // cached now

        await _api.SendAsync(HttpMethod.Put, AdminApiClient.Providers($"/{_betaId}"), Body() with { Name = "Beta Renamed", Slug = "beta-eor" });

        (await client.GetStringAsync(new Uri("/", UriKind.Relative), TestContext.Current.CancellationToken)).ShouldContain("Beta Renamed");
    }

    // ---- helpers ----

    private static SaveProviderRequest Body() => new(
        "Acme Global",
        "acme-global",
        "https://acme.example",
        650,
        80,
        2015,
        "DE",
        "hybrid",
        ["employer-of-record", "global-payroll"],
        12);

    private async Task<AdminProviderDetails> GetAsync(int id) =>
        await AdminApiClient.ReadAsync<AdminProviderDetails>(await _api.GetAsync(AdminApiClient.Providers($"/{id}")));

    private Task<int> IdAsync(string slug) =>
        _factory.QueryAsync(db => db.Providers.IgnoreQueryFilters().Where(p => p.Slug == slug).Select(p => p.Id).SingleAsync());

    private async Task HideAsync(int id) =>
        (await _api.SendAsync(HttpMethod.Patch, AdminApiClient.Providers($"/{id}/visibility"), new { isVisible = false }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
}
