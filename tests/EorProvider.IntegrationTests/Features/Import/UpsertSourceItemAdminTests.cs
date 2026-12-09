using System.Net;
using EorProvider.Api.Domain;
using EorProvider.Api.Features.Import.UpsertSourceItem;
using EorProvider.IntegrationTests.Features.Admin;
using Microsoft.EntityFrameworkCore;
using static EorProvider.IntegrationTests.Features.Import.ImportItems;

namespace EorProvider.IntegrationTests.Features.Import;

/// <summary>
/// The import next to the admin API: it matches hidden providers (no duplicate, still hidden), creates visible ones, and never
/// overwrites facts written by hand (seeded or through the admin API).
/// </summary>
public sealed class UpsertSourceItemAdminTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new() { ImportApiKey = AdminClient.Key };
    private AdminApiClient _api = null!;

    public ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        _api = new AdminApiClient(_factory);
        return ValueTask.CompletedTask;
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    // ---- visibility ----

    [Fact]
    public async Task Put_NewProvider_IsVisible()
    {
        var result = await ImportAsync(Item(Provider()));

        (await IsVisibleAsync(result.ProviderId!.Value)).ShouldBeTrue();
    }

    [Fact]
    public async Task Put_SameItemAfterHide_MatchesHiddenProviderAndKeepsItHidden()
    {
        var first = await ImportAsync(Item(Provider(prices: [EorPrice(59900)])));
        await HideAsync(first.ProviderId!.Value);

        var second = await ImportAsync(Item(Provider(prices: [EorPrice(49900)])));

        second.Status.ShouldBe("changed");
        second.ProviderId.ShouldBe(first.ProviderId);
        (await ProviderCountAsync()).ShouldBe(1);
        (await IsVisibleAsync(first.ProviderId.Value)).ShouldBeFalse();
    }

    [Fact]
    public async Task Put_OtherSourceWithAliasOfHiddenProvider_MatchesWithoutDuplicate()
    {
        var first = await ImportAsync(Item(Provider(name: "Deel", aliases: ["Deel Inc"])));
        await HideAsync(first.ProviderId!.Value);

        var second = await ImportAsync(Item(Provider(name: "DEEL INC"), "eorselect", "https://eorselect.example/deel"));

        second.ProviderId.ShouldBe(first.ProviderId);
        (await ProviderCountAsync()).ShouldBe(1);
        (await IsVisibleAsync(first.ProviderId.Value)).ShouldBeFalse();
    }

    [Fact]
    public async Task Put_NameOfHiddenHandEnteredProvider_MatchesByName()
    {
        await _factory.SeedAsync(db => db.Providers.Add(new Provider { Name = "Remote", IsVisible = false }));

        var result = await ImportAsync(Item(Provider(name: "remote")));

        (await ProviderCountAsync()).ShouldBe(1);
        (await IsVisibleAsync(result.ProviderId!.Value)).ShouldBeFalse();
    }

    [Fact]
    public async Task Put_DifferentProviderWithSlugOfHiddenProvider_AppendsSuffix()
    {
        var hidden = await ImportAsync(Item(Provider(name: "Acme Inc")));
        await HideAsync(hidden.ProviderId!.Value);

        var second = await ImportAsync(Item(Provider(name: "Acme, Inc."), "eorselect", "https://eorselect.example/acme"));

        second.ProviderId.ShouldNotBe(hidden.ProviderId);
        var slug = await _factory.QueryAsync(db => db.Providers.IgnoreQueryFilters().Where(p => p.Id == second.ProviderId).Select(p => p.Slug).SingleAsync());
        slug.ShouldBe("acme-inc-2");
    }

    // ---- manual facts ----

    [Fact]
    public async Task Put_ReimportAfterAdminEditedImportedTerm_KeepsAdminValue()
    {
        var first = await ImportAsync(Item(Provider(terms: [new TermRequest("Deposit", "Charged", "imported", null, Older)])));
        var id = first.ProviderId!.Value;
        (await _api.SendAsync(HttpMethod.Put, AdminApiClient.Providers($"/{id}/terms/deposit"), new { status = "none", text = "by admin" }))
            .StatusCode.ShouldBe(HttpStatusCode.OK);

        await ImportAsync(Item(Provider(terms: [new TermRequest("Deposit", "Charged", "imported again", null, Newer)])));

        var term = await _factory.QueryAsync(db => db.ProviderTerms.SingleAsync(t => t.ProviderId == id));
        (term.Text, term.Status, term.SourceItemId).ShouldBe(("by admin", TermStatus.None, (int?)null));
    }

    [Fact]
    public async Task Put_AdminEditOfImportedRating_MakesItManual()
    {
        var first = await ImportAsync(Item(Provider(ratings: [new RatingRequest("G2", 4.5m, 5m, 100, null, Older)])));
        var id = first.ProviderId!.Value;
        (await _factory.QueryAsync(db => db.ProviderRatings.SingleAsync(r => r.ProviderId == id))).SourceItemId.ShouldNotBeNull(); // premise

        await _api.SendAsync(HttpMethod.Put, AdminApiClient.Providers($"/{id}/ratings/g2"), new { score = 4.0m });

        (await _factory.QueryAsync(db => db.ProviderRatings.SingleAsync(r => r.ProviderId == id))).SourceItemId.ShouldBeNull();
    }

    [Fact]
    public async Task Put_ChangedPayloadDroppingAdminEditedPrice_KeepsIt()
    {
        var first = await ImportAsync(Item(Provider(prices: [EorPrice(59900)])));
        var id = first.ProviderId!.Value;
        var priceId = await _factory.QueryAsync(db => db.ProviderPrices.Where(f => f.ProviderId == id).Select(f => f.Id).SingleAsync());
        (await _api.SendAsync(HttpMethod.Put, AdminApiClient.Providers($"/{id}/prices/{priceId}"),
            new { service = "eor", status = "published", amount = 555m, currency = "USD" })).StatusCode.ShouldBe(HttpStatusCode.OK);

        await ImportAsync(Item(Provider(terms: [new TermRequest("Deposit", "None", null, null, Older)]))); // no prices any more

        var price = await _factory.QueryAsync(db => db.ProviderPrices.SingleAsync(f => f.ProviderId == id));
        (price.Id, price.AmountMinor).ShouldBe((priceId, (long?)55500));
    }

    [Fact]
    public async Task Put_AdminAddedCountry_IsNotOverwrittenByImport()
    {
        var first = await ImportAsync(Item(Provider()));
        var id = first.ProviderId!.Value;
        await _api.SendAsync(HttpMethod.Put, AdminApiClient.Providers($"/{id}/countries/DE"), new { coverage = "owned-entity", legalEntityName = "by admin" });

        await ImportAsync(Item(Provider(countries: [new CountryRequest("DE", "Partner", "imported", null, Newer)])));

        var country = await _factory.QueryAsync(db => db.ProviderCountries.SingleAsync(c => c.ProviderId == id));
        (country.Coverage, country.LegalEntityName, country.SourceItemId).ShouldBe((CountryCoverage.OwnedEntity, "by admin", (int?)null));
    }

    // ---- helpers ----

    private Task<UpsertSourceItemResponse> ImportAsync(UpsertSourceItemRequest request) => PutAsync(_factory, request, AdminClient.Key);

    private async Task HideAsync(int id) =>
        (await _api.SendAsync(HttpMethod.Patch, AdminApiClient.Providers($"/{id}/visibility"), new { isVisible = false }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

    private Task<bool> IsVisibleAsync(int id) =>
        _factory.QueryAsync(db => db.Providers.IgnoreQueryFilters().Where(p => p.Id == id).Select(p => p.IsVisible).SingleAsync());

    private Task<int> ProviderCountAsync() => _factory.QueryAsync(db => db.Providers.IgnoreQueryFilters().CountAsync());
}
