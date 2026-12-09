using EorProvider.Api.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace EorProvider.IntegrationTests.Infrastructure.Database;

/// <summary>
/// The <c>AddServices</c>, <c>MigrateProviderServices</c> and <c>DropLegacyServicesColumn</c> migrations against a database that
/// already holds providers with the old <c>Providers.Services</c> bit flags (1 eor, now employer-of-record; 2 contractor-of-record, 4 contractor-management,
/// 8 global-payroll, 16 peo, 32 visa-immigration). Each test gets its own temp SQLite file, migrated with the app's migrator.
/// </summary>
public sealed class ProviderServicesMigrationTests : IAsyncDisposable
{
    /// <summary>The last migration before the services table existed.</summary>
    private const string BeforeServices = "20261209105116_AddCountries";

    /// <summary>The last migration before the <c>eor</c> service slug became <c>employer-of-record</c>.</summary>
    private const string BeforeRename = "20261209183454_DropLegacyServicesColumn";

    private readonly string _databasePath = Path.Combine(Path.GetTempPath(), $"eorprovider-migration-{Guid.NewGuid():N}.db");

    [Theory]
    [InlineData(0, new string[0])]
    [InlineData(1, new[] { "employer-of-record" })]
    [InlineData(24, new[] { "global-payroll", "peo" })]
    [InlineData(34, new[] { "contractor-of-record", "visa-immigration" })]
    [InlineData(63, new[] { "employer-of-record", "contractor-of-record", "contractor-management", "global-payroll", "peo", "visa-immigration" })]
    public async Task Migrate_LegacyFlags_CopiedToProviderServices(int flags, string[] expected)
    {
        await using var db = await LegacyDatabaseAsync(("Acme", flags));

        await db.Database.MigrateAsync(TestContext.Current.CancellationToken);

        (await SlugsAsync(db, "Acme")).ShouldBe(expected);
    }

    [Fact]
    public async Task Migrate_SeveralProviders_EachGetsOnlyItsOwnServices()
    {
        await using var db = await LegacyDatabaseAsync(("Alpha", 1), ("Beta", 63), ("Gamma", 24), ("Delta", 0));

        await db.Database.MigrateAsync(TestContext.Current.CancellationToken);

        (await SlugsAsync(db, "Alpha")).ShouldBe(["employer-of-record"]);
        (await SlugsAsync(db, "Beta")).Count.ShouldBe(6);
        (await SlugsAsync(db, "Gamma")).ShouldBe(["global-payroll", "peo"]);
        (await SlugsAsync(db, "Delta")).ShouldBeEmpty();
        (await db.ProviderServices.CountAsync(TestContext.Current.CancellationToken)).ShouldBe(9);
    }

    [Fact]
    public async Task Migrate_UndefinedHighBit_IsIgnored()
    {
        await using var db = await LegacyDatabaseAsync(("Acme", 64 | 1));

        await db.Database.MigrateAsync(TestContext.Current.CancellationToken);

        (await SlugsAsync(db, "Acme")).ShouldBe(["employer-of-record"]);
    }

    [Fact]
    public async Task Migrate_LegacyDatabase_SeedsAllServices()
    {
        await using var db = await LegacyDatabaseAsync(("Acme", 1));

        await db.Database.MigrateAsync(TestContext.Current.CancellationToken);

        var services = await db.Services.AsNoTracking().OrderBy(s => s.Id).ToListAsync(TestContext.Current.CancellationToken);
        services.Select(s => (s.Id, s.Slug, s.Name, s.SortOrder)).ShouldBe(ServiceSeed.All.Select(r => (r.Id, r.Slug, r.Name, r.SortOrder)));
    }

    [Fact]
    public async Task Migrate_LegacyDatabase_DropsServicesColumn()
    {
        await using var db = await LegacyDatabaseAsync(("Acme", 1));

        await db.Database.MigrateAsync(TestContext.Current.CancellationToken);

        (await ProviderColumnsAsync(db)).ShouldNotContain("Services");
    }

    [Fact]
    public async Task Migrate_LegacyDatabase_KeepsProviderRows()
    {
        await using var db = await LegacyDatabaseAsync(("Alpha", 1), ("Beta", 0));

        await db.Database.MigrateAsync(TestContext.Current.CancellationToken);

        (await db.Providers.OrderBy(p => p.Name).Select(p => p.Name).ToListAsync(TestContext.Current.CancellationToken)).ShouldBe(["Alpha", "Beta"]);
    }

    [Fact]
    public async Task MigrateDown_BeforeServices_RebuildsFlagsFromRows()
    {
        await using var db = await LegacyDatabaseAsync(("Acme", 24));
        await db.Database.MigrateAsync(TestContext.Current.CancellationToken);
        var id = await db.Providers.Where(p => p.Name == "Acme").Select(p => p.Id).SingleAsync(TestContext.Current.CancellationToken);
        await db.Database.ExecuteSqlAsync(
            $"""INSERT INTO "ProviderServices" ("ProviderId", "ServiceId") VALUES ({id}, {ServiceSeed.Id("employer-of-record")}), ({id}, {ServiceSeed.Id("hris")})""",
            TestContext.Current.CancellationToken);

        await db.GetService<IMigrator>().MigrateAsync(BeforeServices, cancellationToken: TestContext.Current.CancellationToken);

        // eor (1) + global-payroll (8) + peo (16); hris has no flag and is lost.
        (await FlagsAsync(db, "Acme")).ShouldBe(25);
    }

    // ---- RenameEorServiceSlug ----

    [Fact]
    public async Task Migrate_RenameEorServiceSlug_RenamesSlugAndKeepsProviderLinks()
    {
        await using var db = await LegacyDatabaseAsync(("Acme", 1));
        await db.GetService<IMigrator>().MigrateAsync(BeforeRename, cancellationToken: TestContext.Current.CancellationToken);
        (await SlugsAsync(db, "Acme")).ShouldBe(["eor"]); // guards the premise: the old slug exists before the rename

        await db.Database.MigrateAsync(TestContext.Current.CancellationToken);

        (await SlugsAsync(db, "Acme")).ShouldBe(["employer-of-record"]);
        (await db.Services.AsNoTracking().SingleAsync(s => s.Id == 1, TestContext.Current.CancellationToken)).Slug.ShouldBe("employer-of-record");
    }

    [Fact]
    public async Task MigrateDown_BeforeRename_RestoresEorSlug()
    {
        await using var db = await LegacyDatabaseAsync(("Acme", 1));
        await db.Database.MigrateAsync(TestContext.Current.CancellationToken);

        await db.GetService<IMigrator>().MigrateAsync(BeforeRename, cancellationToken: TestContext.Current.CancellationToken);

        (await SlugsAsync(db, "Acme")).ShouldBe(["eor"]);
    }

    public ValueTask DisposeAsync()
    {
        foreach (var file in new[] { _databasePath, $"{_databasePath}-wal", $"{_databasePath}-shm" })
        {
            File.Delete(file);
        }

        return ValueTask.CompletedTask;
    }

    /// <summary>A database migrated up to <see cref="BeforeServices"/>, with providers inserted by SQL (the entity no longer has the column).</summary>
    private async Task<AppDbContext> LegacyDatabaseAsync(params (string Name, int Flags)[] providers)
    {
        var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite($"Data Source={_databasePath};Pooling=False")
            .Options);
        await db.GetService<IMigrator>().MigrateAsync(BeforeServices, cancellationToken: TestContext.Current.CancellationToken);
        (await ProviderColumnsAsync(db)).ShouldContain("Services"); // guards the premise: the legacy column exists here
        foreach (var (name, flags) in providers)
        {
            await db.Database.ExecuteSqlAsync(
                $"""INSERT INTO "Providers" ("Name", "EntityModel", "Services", "UpdatedAt") VALUES ({name}, 'Unknown', {flags}, '2026-01-01 00:00:00+00:00')""",
                TestContext.Current.CancellationToken);
        }

        return db;
    }

    /// <summary>
    /// Ignores query filters: the provider visibility filter reads <c>Providers.IsVisible</c>, which does not exist yet at the
    /// mid-history targets these tests migrate to.
    /// </summary>
    private static Task<List<string>> SlugsAsync(AppDbContext db, string providerName) =>
        db.ProviderServices.AsNoTracking()
            .IgnoreQueryFilters()
            .Where(ps => ps.Provider!.Name == providerName)
            .OrderBy(ps => ps.Service!.SortOrder)
            .Select(ps => ps.Service!.Slug)
            .ToListAsync(TestContext.Current.CancellationToken);

    private static Task<List<string>> ProviderColumnsAsync(AppDbContext db) =>
        db.Database.SqlQuery<string>($"""SELECT "name" AS "Value" FROM pragma_table_info('Providers')""")
            .ToListAsync(TestContext.Current.CancellationToken);

    private static async Task<int> FlagsAsync(AppDbContext db, string providerName) =>
        await db.Database.SqlQuery<int>($"""SELECT "Services" AS "Value" FROM "Providers" WHERE "Name" = {providerName}""")
            .SingleAsync(TestContext.Current.CancellationToken);
}
