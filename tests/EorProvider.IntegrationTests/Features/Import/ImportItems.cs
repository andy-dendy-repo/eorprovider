using System.Net;
using System.Net.Http.Json;
using EorProvider.Api.Features.Import.UpsertSourceItem;

namespace EorProvider.IntegrationTests.Features.Import;

/// <summary>
/// Builds import payloads and posts them to <c>PUT /api/import/items</c> (the factory needs <c>ImportApiKey</c> =
/// <paramref name="key"/>), for tests that combine the import with the admin API or visibility.
/// </summary>
public static class ImportItems
{
    public static readonly DateOnly Older = new(2026, 1, 1);
    public static readonly DateOnly Newer = new(2026, 6, 1);

    public static UpsertSourceItemRequest Item(
        ProviderRequest provider, string sourceKey = "besteor", string url = "https://besteor.example/deel") =>
        new(new SourceRequest(sourceKey, sourceKey, $"https://{sourceKey}.example", "Html", null), url, null, "ProviderProfile", provider);

    public static ProviderRequest Provider(
        string name = "Deel",
        IReadOnlyList<string>? aliases = null,
        IReadOnlyList<PriceRequest>? prices = null,
        IReadOnlyList<TermRequest>? terms = null,
        IReadOnlyList<CountryRequest>? countries = null,
        IReadOnlyList<RatingRequest>? ratings = null) =>
        new(name, aliases, null, null, null, null, ["employer-of-record"], null, null, prices, terms, countries, ratings);

    public static PriceRequest EorPrice(long usdMinor, DateOnly? verifiedOn = null) =>
        new("Eor", null, null, "Published", usdMinor, "USD", usdMinor, "PerEmployeeMonth", "Monthly", true, null, null, verifiedOn ?? Older);

    /// <summary>Posts <paramref name="request"/>, asserts 200 and returns the response.</summary>
    public static async Task<UpsertSourceItemResponse> PutAsync(ApiFactory factory, UpsertSourceItemRequest request, string key)
    {
        ArgumentNullException.ThrowIfNull(factory);
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Import-Key", key);
        var response = await client.PutAsJsonAsync(new Uri("/api/import/items", UriKind.Relative), request, TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return (await response.Content.ReadFromJsonAsync<UpsertSourceItemResponse>(TestContext.Current.CancellationToken)).ShouldNotBeNull();
    }
}
