using System.Globalization;
using EorProvider.Api.Infrastructure.Database;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace EorProvider.IntegrationTests;

/// <summary>Runs the real app (migrations included) against a throwaway SQLite file per factory instance.</summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    private readonly string _databasePath = Path.Combine(Path.GetTempPath(), $"eorprovider-tests-{Guid.NewGuid():N}.db");

    /// <summary>Value for <c>Import:ApiKey</c>; null leaves the import endpoint closed (404).</summary>
    public string? ImportApiKey { get; init; }

    /// <summary>Value for <c>RateLimit:PermitPerMinute</c> (public API requests per client IP per minute); defaults to the production 60.</summary>
    public int RateLimitPermitPerMinute { get; init; } = 60;

    /// <summary>Value for <c>Analytics:GaMeasurementId</c>; null leaves analytics off (no consent banner, no GA script).</summary>
    public string? GaMeasurementId { get; init; }

    /// <summary>Value for <c>Admin:Path</c>; null leaves the admin pages without routes (404).</summary>
    public string? AdminPath { get; init; }

    /// <summary>Value for <c>DataProtection:KeysPath</c>; set the same directory on two factories to let them read each other's cookies.</summary>
    public string? DataProtectionKeysPath { get; init; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Default", $"Data Source={_databasePath};Pooling=False");
        builder.UseSetting("Import:ApiKey", ImportApiKey ?? string.Empty);
        builder.UseSetting("Analytics:GaMeasurementId", GaMeasurementId ?? string.Empty);
        builder.UseSetting("Admin:Path", AdminPath ?? string.Empty);
        builder.UseSetting("DataProtection:KeysPath", DataProtectionKeysPath ?? string.Empty);
        builder.UseSetting("RateLimit:PermitPerMinute", RateLimitPermitPerMinute.ToString(CultureInfo.InvariantCulture));
    }

    public async Task SeedAsync(Action<AppDbContext> seed)
    {
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        seed(db);
        await db.SaveChangesAsync();
    }

    public async Task<T> QueryAsync<T>(Func<AppDbContext, Task<T>> query)
    {
        ArgumentNullException.ThrowIfNull(query);
        await using var scope = Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        foreach (var file in new[] { _databasePath, $"{_databasePath}-wal", $"{_databasePath}-shm" })
        {
            File.Delete(file);
        }
    }
}
