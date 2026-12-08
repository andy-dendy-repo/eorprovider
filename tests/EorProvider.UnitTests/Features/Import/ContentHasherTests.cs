using EorProvider.Api.Features.Import.UpsertSourceItem;

namespace EorProvider.UnitTests.Features.Import;

public sealed class ContentHasherTests
{
    private static ProviderRequest Provider(
        string name = "Deel",
        IReadOnlyList<string>? aliases = null,
        IReadOnlyList<string>? services = null,
        IReadOnlyList<PriceRequest>? prices = null,
        IReadOnlyList<RatingRequest>? ratings = null) =>
        new(name, aliases, "https://deel.example", 2019, "US", "OwnedEntities", services, 150, 100, prices, null, null, ratings);

    private static PriceRequest Price(string? countryCode, long amountMinor) =>
        new("Eor", null, countryCode, "Published", amountMinor, "USD", amountMinor, "PerEmployeeMonth", "Monthly", true, null, null, null);

    private static RatingRequest Rating(string platform, decimal score) =>
        new(platform, score, 5, 100, null, new DateOnly(2026, 1, 1));

    [Fact]
    public void Compute_ListsInDifferentOrder_ReturnsSameHash()
    {
        var first = Provider(
            aliases: ["Deel Inc", "Deel HR"],
            services: ["Eor", "Peo"],
            prices: [Price(null, 59900), Price("DE", 69900)],
            ratings: [Rating("G2", 4.6m), Rating("Trustpilot", 4.2m)]);
        var second = Provider(
            aliases: ["Deel HR", "Deel Inc"],
            services: ["Peo", "Eor"],
            prices: [Price("DE", 69900), Price(null, 59900)],
            ratings: [Rating("Trustpilot", 4.2m), Rating("G2", 4.6m)]);

        ContentHasher.Hash(first).ShouldBe(ContentHasher.Hash(second));
    }

    [Fact]
    public void Compute_KeysInDifferentOrder_ProducesSortedCanonicalJson()
    {
        var json = ContentHasher.Compute(Provider()).Json;

        json.IndexOf("\"countriesCovered\"", StringComparison.Ordinal)
            .ShouldBeLessThan(json.IndexOf("\"name\"", StringComparison.Ordinal));
        json.IndexOf("\"name\"", StringComparison.Ordinal)
            .ShouldBeLessThan(json.IndexOf("\"website\"", StringComparison.Ordinal));
    }

    [Fact]
    public void Compute_ExtraWhitespace_ReturnsSameHash()
    {
        var plain = Provider(name: "Deel", aliases: ["Deel Inc"]);
        var padded = Provider(name: "  Deel \t", aliases: [" Deel Inc  "]);

        ContentHasher.Hash(padded).ShouldBe(ContentHasher.Hash(plain));
    }

    [Fact]
    public void Compute_TrailingZerosInDecimal_ReturnsSameHash()
    {
        var withoutZero = Provider(ratings: [Rating("G2", 4.5m)]);
        var withZero = Provider(ratings: [Rating("G2", 4.50m)]);

        ContentHasher.Hash(withZero).ShouldBe(ContentHasher.Hash(withoutZero));
    }

    [Fact]
    public void Compute_NullVersusEmptyList_ReturnsSameHash()
    {
        var withNull = Provider(aliases: null, prices: null);
        var withEmpty = Provider(aliases: [], prices: []);

        ContentHasher.Hash(withEmpty).ShouldBe(ContentHasher.Hash(withNull));
    }

    [Fact]
    public void Compute_ValueChanged_ReturnsDifferentHash()
    {
        var before = Provider(prices: [Price(null, 59900)]);
        var after = Provider(prices: [Price(null, 49900)]);

        ContentHasher.Hash(after).ShouldNotBe(ContentHasher.Hash(before));
    }

    [Fact]
    public void Compute_AnyPayload_ReturnsLowercaseSha256Hex()
    {
        var hash = ContentHasher.Hash(Provider());

        hash.Length.ShouldBe(64);
        hash.ShouldAllBe(c => char.IsAsciiDigit(c) || (c >= 'a' && c <= 'f'));
    }
}
