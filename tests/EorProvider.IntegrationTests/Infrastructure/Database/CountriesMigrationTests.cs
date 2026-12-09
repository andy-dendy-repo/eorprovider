using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.IntegrationTests.Infrastructure.Database;

/// <summary>The <c>AddCountries</c> migration, applied on app start against an empty SQLite file.</summary>
public sealed class CountriesMigrationTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new();

    public ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        return ValueTask.CompletedTask;
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    [Fact]
    public async Task Migrate_EmptyDatabase_SeedsAllCountries() =>
        (await _factory.QueryAsync(db => db.Countries.CountAsync(TestContext.Current.CancellationToken))).ShouldBe(CountrySeed.All.Count);

    [Fact]
    public async Task Migrate_EmptyDatabase_SeedsKosovoAndGermanyWithAllColumns()
    {
        var countries = await _factory.QueryAsync(db => db.Countries.AsNoTracking()
            .Where(c => c.Code == "XK" || c.Code == "DE")
            .OrderBy(c => c.Code)
            .ToListAsync(TestContext.Current.CancellationToken));

        countries.Select(c => (c.Code, c.Alpha3, c.Name, c.Slug, c.Region)).ShouldBe(
        [
            ("DE", "DEU", "Germany", "germany", "Europe"),
            ("XK", "XKX", "Kosovo", "kosovo", "Europe"),
        ]);
    }

    [Fact]
    public async Task Save_ProviderCountryWithUnseededCode_IsRejectedByForeignKey()
    {
        var save = _factory.SeedAsync(db => db.Providers.Add(new Provider
        {
            Name = "Acme",
            Countries = [new ProviderCountry { CountryCode = "ZZ" }],
        }));

        await Should.ThrowAsync<DbUpdateException>(save);
    }
}
