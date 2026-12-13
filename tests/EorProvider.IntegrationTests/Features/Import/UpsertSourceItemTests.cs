using System.Net;
using System.Net.Http.Json;
using System.Text;
using EorProvider.Api.Domain;
using EorProvider.Api.Features.Import.UpsertSourceItem;
using EorProvider.Api.Features.Providers.ListProviders;
using EorProvider.Api.Infrastructure.Database;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.IntegrationTests.Features.Import;

public sealed class UpsertSourceItemTests : IAsyncLifetime
{
    private const string Key = "test-import-key";
    private static readonly Uri ItemsUri = new("/api/import/items", UriKind.Relative);
    private static readonly DateOnly Older = new(2026, 1, 1);
    private static readonly DateOnly Newer = new(2026, 6, 1);

    private readonly ApiFactory _factory = new() { ImportApiKey = Key };

    public ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        return ValueTask.CompletedTask;
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    // ---- auth and request shape ----

    [Fact]
    public async Task Put_NoKeyConfigured_Returns404()
    {
        await using var closed = new ApiFactory();
        var client = closed.CreateClient();
        client.DefaultRequestHeaders.Add("X-Import-Key", Key);

        var response = await client.PutAsJsonAsync(ItemsUri, Item(), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Put_MissingKey_Returns401()
    {
        var response = await _factory.CreateClient().PutAsJsonAsync(ItemsUri, Item(), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Put_WrongKey_Returns401AndWritesNothing()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Import-Key", "wrong-key");

        var response = await client.PutAsJsonAsync(ItemsUri, Item(), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await _factory.QueryAsync(db => db.SourceItems.CountAsync(TestContext.Current.CancellationToken))).ShouldBe(0);
    }

    [Fact]
    public async Task Put_MalformedJson_Returns400()
    {
        using var content = new StringContent("{ \"url\": ", Encoding.UTF8, "application/json");

        var response = await Client().PutAsync(ItemsUri, content, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Put_WrongContentType_Returns400()
    {
        using var content = new StringContent("url=https://besteor.example/deel", Encoding.UTF8, "text/plain");

        var response = await Client().PutAsync(ItemsUri, content, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await Errors(response)).Keys.ShouldBe(["body"]);
    }

    [Fact]
    public async Task Put_MissingKeyAndWrongContentType_Returns401()
    {
        using var content = new StringContent("url=https://besteor.example/deel", Encoding.UTF8, "text/plain");

        var response = await _factory.CreateClient().PutAsync(ItemsUri, content, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized); // the key check runs before any body handling
    }

    [Fact]
    public async Task Put_MissingUrl_Returns400WithUrlError()
    {
        var response = await Client().PutAsJsonAsync(ItemsUri, Item() with { Url = null }, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await Errors(response)).Keys.ShouldBe(["url"]);
    }

    [Fact]
    public async Task Put_MissingProviderName_Returns400WithNameError()
    {
        var response = await Client().PutAsJsonAsync(ItemsUri, Item(provider: Provider(name: "")), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await Errors(response)).Keys.ShouldBe(["provider.name"]);
    }

    [Fact]
    public async Task Put_InvalidEnum_Returns400WithFieldError()
    {
        var provider = Provider(prices: [EorPrice(59900) with { Status = "Cheap" }]);

        var response = await Client().PutAsJsonAsync(ItemsUri, Item(provider: provider), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await Errors(response)).Keys.ShouldBe(["provider.prices[0].status"]);
    }

    // ---- created / unchanged / changed ----

    [Fact]
    public async Task Put_NewItem_ReturnsCreatedAndStoresRows()
    {
        var provider = Provider(
            prices: [EorPrice(59900)],
            terms: [new TermRequest("Deposit", "Charged", "1 month", null, Older)],
            countries: [new CountryRequest("DE", "OwnedEntity", null, null, Older)],
            ratings: [new RatingRequest("G2", 4.5m, 5m, 100, null, Older)]);

        var result = await PutOkAsync(Item(provider: provider));

        result.Status.ShouldBe("created");
        result.ProviderId.ShouldNotBeNull();
        result.ContentHash.Length.ShouldBe(64);
        var counts = await _factory.QueryAsync(async db => new[]
        {
            await db.Sources.CountAsync(),
            await db.SourceItems.CountAsync(),
            await db.SourceItemVersions.CountAsync(),
            await db.Providers.CountAsync(),
            await db.ProviderPrices.CountAsync(),
            await db.ProviderTerms.CountAsync(),
            await db.ProviderCountries.CountAsync(),
            await db.ProviderRatings.CountAsync(),
        });
        counts.ShouldBe([1, 1, 1, 1, 1, 1, 1, 1]);
        var stored = await _factory.QueryAsync(db => db.Providers.Include(p => p.Aliases).SingleAsync());
        stored.Slug.ShouldBe("deel");
        stored.Aliases.Select(a => a.Alias).ShouldBe(["deel"]);
    }

    [Fact]
    public async Task Put_SamePayloadTwice_ReturnsUnchangedWithOneVersion()
    {
        var first = await PutOkAsync(Item());

        var second = await PutOkAsync(Item());

        second.Status.ShouldBe("unchanged");
        second.SourceItemId.ShouldBe(first.SourceItemId);
        second.ContentHash.ShouldBe(first.ContentHash);
        (await _factory.QueryAsync(db => db.SourceItemVersions.CountAsync())).ShouldBe(1);
    }

    [Fact]
    public async Task Put_ChangedPrice_ReturnsChangedAddsVersionAndUpdatesPrice()
    {
        var first = await PutOkAsync(Item(provider: Provider(prices: [EorPrice(59900)])));

        var second = await PutOkAsync(Item(provider: Provider(prices: [EorPrice(49900)])));

        second.Status.ShouldBe("changed");
        second.ContentHash.ShouldNotBe(first.ContentHash);
        (await _factory.QueryAsync(db => db.SourceItemVersions.CountAsync())).ShouldBe(2);
        var price = await _factory.QueryAsync(db => db.ProviderPrices.SingleAsync());
        price.AmountMinor.ShouldBe(49900);
    }

    [Fact]
    public async Task Put_SamePayloadTwice_KeepsLastChangedAtAndUpdatesLastFetchedAt()
    {
        await PutOkAsync(Item());
        var before = await _factory.QueryAsync(db => db.SourceItems.AsNoTracking().SingleAsync());
        await Task.Delay(20, TestContext.Current.CancellationToken); // make the second timestamp distinguishable

        await PutOkAsync(Item());

        var after = await _factory.QueryAsync(db => db.SourceItems.AsNoTracking().SingleAsync());
        after.LastChangedAt.ShouldBe(before.LastChangedAt);
        after.LastFetchedAt.ShouldBeGreaterThan(before.LastFetchedAt);
    }

    [Fact]
    public async Task Put_SamePayloadAfterFactDeleted_ReturnsUnchangedAndRestoresFact()
    {
        await PutOkAsync(Item(provider: Provider(prices: [EorPrice(59900)])));
        await _factory.QueryAsync(db => db.ProviderPrices.ExecuteDeleteAsync());

        var second = await PutOkAsync(Item(provider: Provider(prices: [EorPrice(59900)])));

        second.Status.ShouldBe("unchanged");
        (await _factory.QueryAsync(db => db.SourceItemVersions.CountAsync())).ShouldBe(1);
        var price = await _factory.QueryAsync(db => db.ProviderPrices.SingleAsync());
        price.AmountMinor.ShouldBe(59900);
        price.SourceItemId.ShouldBe(second.SourceItemId);
    }

    [Fact]
    public async Task Put_SamePayloadAfterProviderDeleted_ReLinksItemToProvider()
    {
        await PutOkAsync(Item(provider: Provider(prices: [EorPrice(59900)])));
        await _factory.QueryAsync(db => db.Providers.ExecuteDeleteAsync());

        var second = await PutOkAsync(Item(provider: Provider(prices: [EorPrice(59900)])));

        second.Status.ShouldBe("unchanged");
        second.ProviderId.ShouldNotBeNull();
        var item = await _factory.QueryAsync(db => db.SourceItems.AsNoTracking().SingleAsync());
        item.ProviderId.ShouldBe(second.ProviderId);
        var provider = await _factory.QueryAsync(db => db.Providers.Include(p => p.Aliases).Include(p => p.Prices).SingleAsync());
        provider.Id.ShouldBe(second.ProviderId!.Value);
        provider.Aliases.Select(a => a.Alias).ShouldBe(["deel"]);
        provider.Prices.Single().AmountMinor.ShouldBe(59900);
    }

    // ---- editor-only fields ----

    [Fact]
    public async Task Put_NewProvider_HasNoSortOrder()
    {
        await PutOkAsync(Item(provider: Provider(prices: [EorPrice(59900)])));

        (await _factory.QueryAsync(db => db.Providers.IgnoreQueryFilters().Select(p => p.SortOrder).SingleAsync())).ShouldBeNull();
    }

    [Fact]
    public async Task Put_ChangedPayloadForExistingProvider_KeepsSortOrder()
    {
        await PutOkAsync(Item(provider: Provider(prices: [EorPrice(59900)])));
        await _factory.QueryAsync(db => db.Providers.IgnoreQueryFilters().ExecuteUpdateAsync(s => s.SetProperty(p => p.SortOrder, 7)));

        var second = await PutOkAsync(Item(provider: Provider(prices: [EorPrice(49900)])));

        second.Status.ShouldBe("changed");
        (await _factory.QueryAsync(db => db.Providers.IgnoreQueryFilters().Select(p => p.SortOrder).SingleAsync())).ShouldBe(7);
    }

    // ---- services ----

    [Fact]
    public async Task Put_ServiceSlugsAndLegacyNames_StoresSeededServices()
    {
        await PutOkAsync(Item(provider: Provider(services: ["global-payroll", "Eor", "VisaSponsorship", "HRIS", "eor", "employer-of-record"])));

        (await StoredServicesAsync()).ShouldBe(["employer-of-record", "global-payroll", "visa-immigration", "hris"]);
    }

    [Fact]
    public async Task Put_LaterPostWithOtherServices_AddsWithoutRemoving()
    {
        await PutOkAsync(Item(provider: Provider(services: ["employer-of-record", "peo"])));

        await PutOkAsync(Item("eorselect", "https://eorselect.example/deel", Provider(services: ["hris", "peo"])));

        (await StoredServicesAsync()).ShouldBe(["employer-of-record", "peo", "hris"]);
    }

    [Fact]
    public async Task Put_ChangedPayloadWithFewerServices_KeepsEarlierServices()
    {
        await PutOkAsync(Item(provider: Provider(services: ["employer-of-record", "peo"])));

        var second = await PutOkAsync(Item(provider: Provider(services: ["employer-of-record"])));

        second.Status.ShouldBe("changed");
        (await StoredServicesAsync()).ShouldBe(["employer-of-record", "peo"]);
    }

    [Fact]
    public async Task Put_ProviderWithHandEnteredServices_KeepsThemAndAddsNew()
    {
        await _factory.SeedAsync(db => db.Providers.Add(new Provider
        {
            Name = "Deel",
            Services = [new() { ServiceId = ServiceSeed.Id("compliance") }, new() { ServiceId = ServiceSeed.Id("employer-of-record") }],
        }));

        await PutOkAsync(Item(provider: Provider(services: ["Eor", "GlobalPayroll"])));

        (await StoredServicesAsync()).ShouldBe(["employer-of-record", "global-payroll", "compliance"]);
    }

    [Fact]
    public async Task Put_NoServices_KeepsStoredServices()
    {
        await PutOkAsync(Item(provider: Provider(services: ["peo"])));

        await PutOkAsync(Item(provider: Provider(services: [])));

        (await StoredServicesAsync()).ShouldBe(["peo"]);
    }

    [Fact]
    public async Task Put_LegacyNameThenSameSlug_IsUnchanged()
    {
        await PutOkAsync(Item(provider: Provider(services: ["GlobalPayroll"])));

        var repost = await PutOkAsync(Item(provider: Provider(services: ["global-payroll"])));

        repost.Status.ShouldBe("unchanged");
    }

    [Fact]
    public async Task Put_UnknownService_Returns400AtItsIndexAndWritesNothing()
    {
        var response = await Client().PutAsJsonAsync(
            ItemsUri, Item(provider: Provider(services: ["employer-of-record", "payroll"])), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await Errors(response)).Keys.ShouldBe(["provider.services[1]"]);
        (await _factory.QueryAsync(db => db.Providers.CountAsync())).ShouldBe(0);
        (await _factory.QueryAsync(db => db.ProviderServices.CountAsync())).ShouldBe(0);
    }

    [Fact]
    public async Task Put_UnknownService_ErrorListsSlugs()
    {
        var response = await Client().PutAsJsonAsync(
            ItemsUri, Item(provider: Provider(services: ["payroll"])), TestContext.Current.CancellationToken);

        (await Errors(response))["provider.services[0]"].ShouldHaveSingleItem().ShouldContain("employer-of-record, contractor-of-record", Case.Sensitive);
    }

    // ---- provider matching ----

    [Fact]
    public async Task Put_SecondSourceWithAliasOfSameProvider_MatchesWithoutDuplicate()
    {
        var first = await PutOkAsync(Item(provider: Provider(name: "Deel", aliases: ["Deel Inc"])));

        var second = await PutOkAsync(Item("eorselect", "https://eorselect.example/deel-inc", Provider(name: "DEEL INC.", aliases: ["deel inc"])));

        second.Status.ShouldBe("created");
        second.ProviderId.ShouldBe(first.ProviderId);
        (await _factory.QueryAsync(db => db.Providers.CountAsync())).ShouldBe(1);
        var aliases = await _factory.QueryAsync(db => db.ProviderAliases.Select(a => a.Alias).ToListAsync());
        aliases.ShouldBe(["deel", "deel inc", "deel inc."], ignoreOrder: true);
    }

    [Fact]
    public async Task Put_ProviderEnteredByHandWithoutAliases_MatchesByName()
    {
        await _factory.SeedAsync(db => db.Providers.Add(new Provider { Name = "Remote", Website = "https://remote.example", BasePriceUsd = 599 }));
        var seededId = await _factory.QueryAsync(db => db.Providers.Select(p => p.Id).SingleAsync());

        var result = await PutOkAsync(Item(provider: Provider(name: "remote")));

        result.ProviderId.ShouldBe(seededId);
        var stored = await _factory.QueryAsync(db => db.Providers.Include(p => p.Aliases).SingleAsync());
        stored.Name.ShouldBe("Remote");
        stored.Website.ShouldBe("https://remote.example");
        stored.Slug.ShouldBe("remote");
        stored.Aliases.Select(a => a.Alias).ShouldBe(["remote"]);
    }

    [Fact]
    public async Task Put_HiddenProviderByName_MatchesWithoutDuplicateAndKeepsItHidden()
    {
        await _factory.SeedAsync(db => db.Providers.Add(new Provider { Name = "Deel", Slug = "deel", IsVisible = false }));
        var seededId = await _factory.QueryAsync(db => db.Providers.IgnoreQueryFilters().Select(p => p.Id).SingleAsync());

        var result = await PutOkAsync(Item(provider: Provider(name: "deel", prices: [EorPrice(59900)])));

        result.ProviderId.ShouldBe(seededId);
        var stored = await _factory.QueryAsync(db => db.Providers.IgnoreQueryFilters().AsNoTracking().SingleAsync());
        stored.IsVisible.ShouldBeFalse();
        stored.Slug.ShouldBe("deel");
        (await _factory.QueryAsync(db => db.ProviderPrices.IgnoreQueryFilters().CountAsync(p => p.ProviderId == seededId))).ShouldBe(1);
    }

    [Fact]
    public async Task Put_HiddenProviderByAlias_MatchesWithoutDuplicate()
    {
        await _factory.SeedAsync(db => db.Providers.Add(new Provider
        {
            Name = "Deel",
            Slug = "deel",
            IsVisible = false,
            Aliases = [new ProviderAlias { Alias = "deel global" }],
        }));

        var result = await PutOkAsync(Item(provider: Provider(name: "Deel Global")));

        result.Status.ShouldBe("created");
        (await _factory.QueryAsync(db => db.Providers.IgnoreQueryFilters().CountAsync())).ShouldBe(1);
        (await _factory.QueryAsync(db => db.Providers.IgnoreQueryFilters().SingleAsync())).IsVisible.ShouldBeFalse();
    }

    [Fact]
    public async Task Put_ImportedThenHiddenThenReimportedChanged_StaysHidden()
    {
        var first = await PutOkAsync(Item(provider: Provider(prices: [EorPrice(59900)])));
        await _factory.QueryAsync(db => db.Providers.Where(p => p.Id == first.ProviderId).ExecuteUpdateAsync(s => s.SetProperty(p => p.IsVisible, false)));

        var second = await PutOkAsync(Item(provider: Provider(prices: [EorPrice(49900)])));

        second.Status.ShouldBe("changed");
        second.ProviderId.ShouldBe(first.ProviderId);
        (await _factory.QueryAsync(db => db.Providers.IgnoreQueryFilters().SingleAsync())).IsVisible.ShouldBeFalse();
        (await _factory.QueryAsync(db => db.ProviderPrices.IgnoreQueryFilters().SingleAsync())).AmountMinor.ShouldBe(49900);
    }

    [Fact]
    public async Task Put_FactsWrittenThroughAdminApi_AreNotOverwritten()
    {
        var first = await PutOkAsync(Item(provider: Provider(terms: [new TermRequest("Deposit", "Charged", "imported", null, Older)])));
        var admin = new Admin.AdminApiClient(_factory, Key);
        (await admin.PutAsync($"/{first.ProviderId}/terms/Deposit", new { status = "None", text = "admin says none" }))
            .StatusCode.ShouldBe(HttpStatusCode.OK);

        await PutOkAsync(Item(provider: Provider(terms: [new TermRequest("Deposit", "Charged", "imported again", null, Newer)])));

        var term = await _factory.QueryAsync(db => db.ProviderTerms.AsNoTracking().SingleAsync());
        term.Text.ShouldBe("admin says none");
        term.Status.ShouldBe(TermStatus.None);
        term.SourceItemId.ShouldBeNull();
    }

    [Fact]
    public async Task Put_ReimportChanged_LeavesDescriptionUntouched()
    {
        var first = await PutOkAsync(Item(provider: Provider(prices: [EorPrice(59900)])));
        await _factory.QueryAsync(db => db.Providers.Where(p => p.Id == first.ProviderId)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Description, "Written by the editors.")));

        var second = await PutOkAsync(Item(provider: Provider(prices: [EorPrice(49900)])));

        second.Status.ShouldBe("changed");
        (await _factory.QueryAsync(db => db.Providers.Where(p => p.Id == first.ProviderId).Select(p => p.Description).SingleAsync()))
            .ShouldBe("Written by the editors.");
    }

    [Fact]
    public async Task Put_NewProvider_HasNoDescription()
    {
        var created = await PutOkAsync(Item());

        (await _factory.QueryAsync(db => db.Providers.Where(p => p.Id == created.ProviderId).Select(p => p.Description).SingleAsync())).ShouldBeNull();
    }

    [Fact]
    public async Task Put_DifferentProviderWithSameSlug_AppendsSuffix()
    {
        await PutOkAsync(Item(provider: Provider(name: "Acme Inc")));

        var second = await PutOkAsync(Item("eorselect", "https://eorselect.example/acme", Provider(name: "Acme, Inc.")));

        var slug = await _factory.QueryAsync(db => db.Providers.Where(p => p.Id == second.ProviderId).Select(p => p.Slug).SingleAsync());
        slug.ShouldBe("acme-inc-2");
    }

    // ---- facts ----

    [Fact]
    public async Task Put_OlderVerifiedOnFromAnotherSource_DoesNotOverwrite()
    {
        await PutOkAsync(Item(provider: Provider(prices: [EorPrice(59900, Newer)])));

        await PutOkAsync(Item("eorselect", "https://eorselect.example/deel", Provider(prices: [EorPrice(39900, Older)])));

        var price = await _factory.QueryAsync(db => db.ProviderPrices.SingleAsync());
        price.AmountMinor.ShouldBe(59900);
        price.VerifiedOn.ShouldBe(Newer);
    }

    [Fact]
    public async Task Put_NewerVerifiedOnFromAnotherSource_Overwrites()
    {
        await PutOkAsync(Item(provider: Provider(prices: [EorPrice(59900, Older)])));

        var second = await PutOkAsync(Item("eorselect", "https://eorselect.example/deel", Provider(prices: [EorPrice(39900, Newer)])));

        var price = await _factory.QueryAsync(db => db.ProviderPrices.SingleAsync());
        price.AmountMinor.ShouldBe(39900);
        price.SourceItemId.ShouldBe(second.SourceItemId);
    }

    [Fact]
    public async Task Put_FactEnteredByHand_IsNeverOverwritten()
    {
        await _factory.SeedAsync(db => db.Providers.Add(new Provider
        {
            Name = "Deel",
            Terms = [new ProviderTerm { Kind = TermKind.Deposit, Status = TermStatus.Charged, Text = "by hand", VerifiedOn = Older }],
        }));

        await PutOkAsync(Item(provider: Provider(terms: [new TermRequest("Deposit", "None", "imported", null, Newer)])));

        var term = await _factory.QueryAsync(db => db.ProviderTerms.SingleAsync());
        term.Text.ShouldBe("by hand");
        term.SourceItemId.ShouldBeNull();
    }

    [Fact]
    public async Task Put_FactDroppedFromPayload_IsDeleted()
    {
        await PutOkAsync(Item(provider: Provider(countries:
        [
            new CountryRequest("DE", "OwnedEntity", null, null, Older),
            new CountryRequest("FR", "Partner", null, null, Older),
        ])));

        await PutOkAsync(Item(provider: Provider(countries: [new CountryRequest("DE", "OwnedEntity", null, null, Older)])));

        var codes = await _factory.QueryAsync(db => db.ProviderCountries.Select(c => c.CountryCode).ToListAsync());
        codes.ShouldBe(["DE"]);
    }

    [Fact]
    public async Task Put_FactTakenOverThenDroppedByAnotherSource_IsRestoredByUnchangedRepost()
    {
        var a = Item(provider: Provider(prices: [EorPrice(59900, Older)]));
        var first = await PutOkAsync(a);
        await PutOkAsync(Item("eorselect", "https://eorselect.example/deel", Provider(prices: [EorPrice(59900, Newer)])));
        await PutOkAsync(Item("eorselect", "https://eorselect.example/deel", Provider()));
        (await _factory.QueryAsync(db => db.ProviderPrices.CountAsync())).ShouldBe(0);

        var repost = await PutOkAsync(a);

        repost.Status.ShouldBe("unchanged");
        var price = await _factory.QueryAsync(db => db.ProviderPrices.SingleAsync());
        price.AmountMinor.ShouldBe(59900);
        price.VerifiedOn.ShouldBe(Older);
        price.SourceItemId.ShouldBe(first.SourceItemId);
    }

    // ---- denormalized CountriesCovered ----

    [Fact]
    public async Task Put_CountriesCoveredInPayload_OverwritesExistingValue()
    {
        await _factory.SeedAsync(db => db.Providers.Add(new Provider { Name = "Deel", CountriesCovered = 100 }));

        await PutOkAsync(Item(provider: Provider(countriesCovered: 150)));

        (await _factory.QueryAsync(db => db.Providers.Select(p => p.CountriesCovered).SingleAsync())).ShouldBe(150);
    }

    [Fact]
    public async Task Put_NoCountriesCoveredInPayload_KeepsExistingValue()
    {
        await _factory.SeedAsync(db => db.Providers.Add(new Provider { Name = "Deel", CountriesCovered = 100 }));

        await PutOkAsync(Item(provider: Provider(countries: [new CountryRequest("DE", "OwnedEntity", null, null, Older)])));

        (await _factory.QueryAsync(db => db.Providers.Select(p => p.CountriesCovered).SingleAsync())).ShouldBe(100);
    }

    [Fact]
    public async Task Put_NoCountriesCoveredInPayloadAndNoneStored_FillsFromCountryRows()
    {
        await PutOkAsync(Item(provider: Provider(countries:
        [
            new CountryRequest("DE", "OwnedEntity", null, null, Older),
            new CountryRequest("FR", "Partner", null, null, Older),
        ])));

        (await _factory.QueryAsync(db => db.Providers.Select(p => p.CountriesCovered).SingleAsync())).ShouldBe(2);
    }

    // ---- denormalized BasePriceUsd ----

    [Fact]
    public async Task Put_PublishedGlobalEorPrice_RecomputesBasePriceVisibleInList()
    {
        await PutOkAsync(Item(provider: Provider(prices:
        [
            EorPrice(59900),
            EorPrice(49950) with { Plan = "Lite" },
            EorPrice(19900) with { CountryCode = "IN" },
            EorPrice(9900) with { Service = "ContractorManagement", Period = "PerContractorMonth" },
        ])));

        var providers = await _factory.CreateClient().GetFromJsonAsync<ProviderListResponse>(
            new Uri("/api/providers", UriKind.Relative), TestContext.Current.CancellationToken);

        providers.ShouldNotBeNull();
        providers.Items.Single().BasePriceUsd.ShouldBe(500);
    }

    [Fact]
    public async Task Put_NoPublishedGlobalEorPrice_KeepsHandEnteredBasePrice()
    {
        await _factory.SeedAsync(db => db.Providers.Add(new Provider { Name = "Deel", BasePriceUsd = 599 }));

        await PutOkAsync(Item(provider: Provider(prices: [EorPrice(null) with { Status = "QuoteOnly", Currency = null, AmountUsdMinor = null }])));

        var providers = await _factory.CreateClient().GetFromJsonAsync<ProviderListResponse>(
            new Uri("/api/providers", UriKind.Relative), TestContext.Current.CancellationToken);

        providers.ShouldNotBeNull();
        providers.Items.Single().BasePriceUsd.ShouldBe(599);
    }

    // ---- countries ----

    [Fact]
    public async Task Put_CountryNamesAndAlpha3Codes_StoresAlpha2Codes()
    {
        var countries = new[]
        {
            new CountryRequest("United Kingdom", "OwnedEntity", null, null, Older),
            new CountryRequest("USA", "Partner", null, null, Older),
            new CountryRequest("DEU", "Partner", null, null, Older),
        };
        var provider = Provider(prices: [EorPrice(69900) with { CountryCode = "Germany" }], countries: countries);
        provider = provider with { HeadquartersCountry = "u.k." };

        await PutOkAsync(Item(provider: provider));

        var stored = await _factory.QueryAsync(async db => new
        {
            Headquarters = await db.Providers.Select(p => p.HeadquartersCountry).SingleAsync(),
            Price = await db.ProviderPrices.Select(p => p.CountryCode).SingleAsync(),
            Countries = await db.ProviderCountries.OrderBy(c => c.CountryCode).Select(c => c.CountryCode).ToListAsync(),
        });
        stored.Headquarters.ShouldBe("GB");
        stored.Price.ShouldBe("DE");
        stored.Countries.ShouldBe(["DE", "GB", "US"]);
    }

    [Fact]
    public async Task Put_NameAndCodeOfSameCountry_SecondPostIsUnchanged()
    {
        await PutOkAsync(Item(provider: Provider(countries: [new CountryRequest("Germany", "OwnedEntity", null, null, Older)])));

        var second = await PutOkAsync(Item(provider: Provider(countries: [new CountryRequest("DE", "OwnedEntity", null, null, Older)])));

        second.Status.ShouldBe("unchanged"); // the hash is taken after resolution
    }

    [Fact]
    public async Task Put_UnknownCountry_Returns400AtFieldAndWritesNothing()
    {
        var provider = Provider(countries: [new CountryRequest("DE", null, null, null, null), new CountryRequest("Atlantis", null, null, null, null)]);

        var response = await Client().PutAsJsonAsync(ItemsUri, Item(provider: provider), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var errors = await Errors(response);
        errors.Keys.ShouldBe(["provider.countries[1].countryCode"]);
        errors["provider.countries[1].countryCode"].ShouldBe([UpsertSourceItemValidator.UnknownCountry]);
        (await _factory.QueryAsync(db => db.SourceItems.CountAsync(TestContext.Current.CancellationToken))).ShouldBe(0);
    }

    [Fact]
    public async Task Put_UnknownHeadquartersCountry_Returns400AtField()
    {
        var response = await Client().PutAsJsonAsync(
            ItemsUri, Item(provider: Provider() with { HeadquartersCountry = "ZZ" }), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await Errors(response)).Keys.ShouldBe(["provider.headquartersCountry"]);
    }

    // ---- country prices equal to a global price ----

    [Fact]
    public async Task Put_CountryPriceEqualToGlobal_IsDeleted()
    {
        await PutOkAsync(Item(provider: Provider(prices: [EorPrice(59900), EorPrice(59900) with { CountryCode = "DE" }])));

        var countries = await _factory.QueryAsync(db => db.ProviderPrices.Select(p => p.CountryCode).ToListAsync());
        countries.ShouldBe([null]);
    }

    [Theory]
    [InlineData("amount")]
    [InlineData("plan")]
    [InlineData("currency")]
    [InlineData("period")]
    [InlineData("status")]
    public async Task Put_CountryPriceDifferingFromGlobal_IsKept(string difference)
    {
        var country = EorPrice(59900) with { CountryCode = "DE" };
        country = difference switch
        {
            "amount" => country with { AmountMinor = 69900, AmountUsdMinor = 69900 },
            "plan" => country with { Plan = "Growth" },
            "currency" => country with { Currency = "EUR" },
            "period" => country with { Period = "PerContractorMonth" },
            "status" => country with { Status = "QuoteOnly" },
            _ => throw new ArgumentOutOfRangeException(nameof(difference)),
        };

        await PutOkAsync(Item(provider: Provider(prices: [EorPrice(59900), country])));

        var countries = await _factory.QueryAsync(db => db.ProviderPrices.OrderBy(p => p.CountryCode).Select(p => p.CountryCode).ToListAsync());
        countries.ShouldBe([null, "DE"]);
    }

    [Fact]
    public async Task Put_HandEnteredCountryPriceEqualToGlobal_IsKept()
    {
        await _factory.SeedAsync(db => db.Providers.Add(new Provider
        {
            Name = "Deel",
            Prices =
            [
                new ProviderPrice
                {
                    Service = ServiceKind.Eor,
                    CountryCode = "DE",
                    Status = PriceStatus.Published,
                    AmountMinor = 59900,
                    Currency = "USD",
                    Period = PricePeriod.PerEmployeeMonth,
                },
            ],
        }));

        await PutOkAsync(Item(provider: Provider(prices: [EorPrice(59900)])));

        var rows = await _factory.QueryAsync(db => db.ProviderPrices.OrderBy(p => p.CountryCode).Select(p => new { p.CountryCode, p.SourceItemId }).ToListAsync());
        rows.Count.ShouldBe(2);
        rows[1].CountryCode.ShouldBe("DE");
        rows[1].SourceItemId.ShouldBeNull();
    }

    [Fact]
    public async Task Put_GlobalPriceFromAnotherSourceAfterCountryPrices_DeletesEqualCountryPrices()
    {
        await PutOkAsync(Item(provider: Provider(prices:
        [
            EorPrice(59900) with { CountryCode = "DE" },
            EorPrice(59900) with { CountryCode = "FR" },
            EorPrice(79900) with { CountryCode = "CH" },
        ])));
        (await _factory.QueryAsync(db => db.ProviderPrices.CountAsync())).ShouldBe(3); // no global price yet: all kept

        await PutOkAsync(Item("eorselect", "https://eorselect.example/deel", Provider(prices: [EorPrice(59900)])));

        var countries = await _factory.QueryAsync(db => db.ProviderPrices.OrderBy(p => p.CountryCode).Select(p => p.CountryCode).ToListAsync());
        countries.ShouldBe([null, "CH"]);
    }

    [Fact]
    public async Task Put_CountryPricesAfterGlobalPriceFromAnotherSource_DeletesEqualCountryPrices()
    {
        await PutOkAsync(Item("eorselect", "https://eorselect.example/deel", Provider(prices: [EorPrice(59900)])));

        await PutOkAsync(Item(provider: Provider(prices:
        [
            EorPrice(59900) with { CountryCode = "DE" },
            EorPrice(79900) with { CountryCode = "CH" },
        ])));

        var countries = await _factory.QueryAsync(db => db.ProviderPrices.OrderBy(p => p.CountryCode).Select(p => p.CountryCode).ToListAsync());
        countries.ShouldBe([null, "CH"]);
    }

    [Fact]
    public async Task Put_CollapsedCountryPrices_DoNotChangeBasePrice()
    {
        await PutOkAsync(Item(provider: Provider(prices:
        [
            EorPrice(59900),
            EorPrice(59900) with { CountryCode = "DE" },
            EorPrice(19900) with { CountryCode = "IN" },
        ])));

        (await _factory.QueryAsync(db => db.Providers.Select(p => p.BasePriceUsd).SingleAsync())).ShouldBe(599);
        (await _factory.QueryAsync(db => db.ProviderPrices.CountAsync())).ShouldBe(2);
    }

    [Fact]
    public async Task Put_CollapsedPayloadPostedAgain_IsUnchangedAndStaysCollapsed()
    {
        var item = Item(provider: Provider(prices: [EorPrice(59900), EorPrice(59900) with { CountryCode = "DE" }]));
        await PutOkAsync(item);

        var repost = await PutOkAsync(item);

        repost.Status.ShouldBe("unchanged");
        (await _factory.QueryAsync(db => db.ProviderPrices.Select(p => p.CountryCode).ToListAsync())).ShouldBe([null]);
    }

    // ---- helpers ----

    private HttpClient Client()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Import-Key", Key);
        return client;
    }

    /// <summary>Slugs of the single stored provider's services, in display order.</summary>
    private Task<List<string>> StoredServicesAsync() =>
        _factory.QueryAsync(db => db.ProviderServices
            .OrderBy(ps => ps.Service!.SortOrder).Select(ps => ps.Service!.Slug).ToListAsync());

    private async Task<UpsertSourceItemResponse> PutOkAsync(UpsertSourceItemRequest request)
    {
        var response = await Client().PutAsJsonAsync(ItemsUri, request, TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        var body = await response.Content.ReadFromJsonAsync<UpsertSourceItemResponse>(TestContext.Current.CancellationToken);
        return body.ShouldNotBeNull();
    }

    private static async Task<IDictionary<string, string[]>> Errors(HttpResponseMessage response)
    {
        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(TestContext.Current.CancellationToken);
        return problem.ShouldNotBeNull().Errors;
    }

    private static UpsertSourceItemRequest Item(
        string sourceKey = "besteor", string url = "https://besteor.example/deel", ProviderRequest? provider = null) =>
        new(
            new SourceRequest(sourceKey, sourceKey, $"https://{sourceKey}.example", "Html", null),
            url,
            null,
            "ProviderProfile",
            provider ?? Provider());

    private static ProviderRequest Provider(
        string name = "Deel",
        IReadOnlyList<string>? aliases = null,
        IReadOnlyList<PriceRequest>? prices = null,
        IReadOnlyList<TermRequest>? terms = null,
        IReadOnlyList<CountryRequest>? countries = null,
        IReadOnlyList<RatingRequest>? ratings = null,
        int? countriesCovered = null,
        IReadOnlyList<string>? services = null) =>
        new(name, aliases, null, null, null, null, services ?? ["Eor"], countriesCovered, null, prices, terms, countries, ratings);

    private static PriceRequest EorPrice(long? usdMinor, DateOnly? verifiedOn = null) =>
        new("Eor", null, null, "Published", usdMinor, "USD", usdMinor, "PerEmployeeMonth", "Monthly", true, null, null, verifiedOn);
}
