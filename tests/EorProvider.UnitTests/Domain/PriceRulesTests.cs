using EorProvider.Api.Domain;

namespace EorProvider.UnitTests.Domain;

public sealed class PriceRulesTests
{
    // ---- Median ----

    [Fact]
    public void Median_Empty_ReturnsNull() =>
        PriceRules.Median([]).ShouldBeNull();

    [Fact]
    public void Median_Single_ReturnsValue() =>
        PriceRules.Median([599]).ShouldBe(599);

    [Fact]
    public void Median_OddCountUnsorted_ReturnsMiddleValue() =>
        PriceRules.Median([900, 100, 500]).ShouldBe(500);

    [Fact]
    public void Median_EvenCount_ReturnsMeanOfMiddleValues() =>
        PriceRules.Median([400, 100, 200, 300]).ShouldBe(250);

    [Fact]
    public void Median_EvenCountHalfDollar_RoundsAwayFromZero() =>
        PriceRules.Median([1, 2]).ShouldBe(2);

    [Fact]
    public void Median_LargeValues_DoNotOverflow() =>
        PriceRules.Median([int.MaxValue, int.MaxValue]).ShouldBe(int.MaxValue);

    // ---- WholeUsd ----

    [Theory]
    [InlineData(0L, 0)]
    [InlineData(1L, 1)]
    [InlineData(39900L, 399)]
    [InlineData(39901L, 400)]
    [InlineData(long.MaxValue, int.MaxValue)]
    public void WholeUsd_Cents_RoundsUpToWholeDollars(long cents, int expected) =>
        PriceRules.WholeUsd(cents).ShouldBe(expected);

    // ---- UsdMinor ----

    [Theory]
    [InlineData(23050L, 20000L, "EUR", 23050L)]
    [InlineData(null, 40000L, "USD", 40000L)]
    [InlineData(null, 20000L, "EUR", null)]
    [InlineData(null, null, "USD", null)]
    public void UsdMinor_Row_PrefersConvertedThenUsdAmount(long? usd, long? amount, string currency, long? expected) =>
        PriceRules.UsdMinor(usd, amount, currency).ShouldBe(expected);
}
