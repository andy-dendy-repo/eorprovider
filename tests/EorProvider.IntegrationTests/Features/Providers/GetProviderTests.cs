using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using EorProvider.Api.Domain;
using EorProvider.Api.Features.Providers.GetProvider;
using EorProvider.Api.Infrastructure.Database;

namespace EorProvider.IntegrationTests.Features.Providers;

/// <summary>GET /api/providers/{slug}. Seed: <see cref="SiteSeed"/> plus a directory listing of Alpha.</summary>
public sealed class GetProviderTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new();

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(db =>
        {
            SiteSeed.Providers(db);
            var source = new Source { Key = "besteor", Name = "Best EOR", BaseUrl = "https://besteor.example" };
            db.Sources.Add(source);
            db.SourceItems.Add(new SourceItem
            {
                Source = source,
                Provider = db.Providers.Local.Single(p => p.Slug == "alpha-eor"),
                Url = "https://besteor.example/alpha",
                ContentHash = new string('a', 64),
            });
        });
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    [Fact]
    public async Task Get_KnownSlug_Returns200Json()
    {
        var response = await GetAsync("/api/providers/alpha-eor");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/json");
    }

    [Fact]
    public async Task Get_KnownSlug_ReturnsProviderFacts()
    {
        var details = await ReadAsync("/api/providers/alpha-eor");

        details.Slug.ShouldBe("alpha-eor");
        details.Name.ShouldBe("Alpha EOR");
        details.BasePriceUsd.ShouldBe(399);
        details.BasePriceCheckedOn.ShouldBe(new DateOnly(2026, 10, 15));
        details.BasePriceSourceUrl.ShouldBe("https://alpha.example/pricing");
        details.EntityModel.ShouldBe("OwnedEntities");
        details.Services.ShouldBe(["employer-of-record"]);
        details.Aliases.ShouldBe(["alpha global"]);
        details.Terms.ShouldHaveSingleItem().Kind.ShouldBe("Deposit");
        details.Countries.ShouldHaveSingleItem().ShouldBe(new ProviderCountryDetails("US", "United States", "OwnedEntity"));
    }

    [Fact]
    public async Task Get_ProviderWithSeveralServices_ReturnsSlugsInSortOrder()
    {
        await _factory.SeedAsync(db => db.Providers.Add(new Provider
        {
            Name = "Omega EOR",
            Slug = "omega-eor",
            Services =
            [
                new() { ServiceId = ServiceSeed.Id("compliance") },
                new() { ServiceId = ServiceSeed.Id("visa-immigration") },
                new() { ServiceId = ServiceSeed.Id("employer-of-record") },
            ],
        }));

        var details = await ReadAsync("/api/providers/omega-eor");

        details.Services.ShouldBe(["employer-of-record", "visa-immigration", "compliance"]);
    }

    [Fact]
    public async Task Get_ProviderWithoutServices_ReturnsEmptyServices()
    {
        await _factory.SeedAsync(db => db.Providers.Add(new Provider { Name = "Bare EOR", Slug = "bare-eor" }));

        (await ReadAsync("/api/providers/bare-eor")).Services.ShouldBeEmpty();
    }

    [Fact]
    public async Task Get_ProviderWithDirectoryListing_JsonHasNoSources()
    {
        var json = await (await GetAsync("/api/providers/alpha-eor")).Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        using var document = JsonDocument.Parse(json);
        document.RootElement.EnumerateObject().Select(p => p.Name).ShouldNotContain("sources");
        json.ShouldNotContain("besteor.example", Case.Sensitive);
        json.ShouldNotContain("Best EOR", Case.Sensitive);
    }

    [Fact]
    public async Task Get_KnownSlug_StillReturnsFactSourceUrls() =>
        (await ReadAsync("/api/providers/alpha-eor")).Prices.ShouldHaveSingleItem().SourceUrl.ShouldBe("https://alpha.example/pricing");

    [Fact]
    public async Task Get_KnownSlug_AlternativesAreClosestPricedProvidersWithSlugs() =>
        (await ReadAsync("/api/providers/alpha-eor")).Alternatives.Select(a => a.Slug).ShouldBe(["beta-eor"]);

    [Theory]
    [InlineData("/api/providers/no-such-provider")]
    [InlineData("/api/providers/Bad_Slug")]
    public async Task Get_UnknownSlug_Returns404WithEmptyBody(string url)
    {
        var response = await GetAsync(url);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldBeEmpty();
    }

    private Task<HttpResponseMessage> GetAsync(string url) =>
        _factory.CreateClient().GetAsync(new Uri(url, UriKind.Relative), TestContext.Current.CancellationToken);

    private async Task<ProviderDetails> ReadAsync(string url)
    {
        var response = await GetAsync(url);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<ProviderDetails>(TestContext.Current.CancellationToken)).ShouldNotBeNull();
    }
}
