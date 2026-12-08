using EorProvider.Api.Infrastructure.Database.Entities;
using EorProvider.Api.Infrastructure.Web;

namespace EorProvider.UnitTests.Infrastructure.Web;

public sealed class SiteDataTests
{
    // ---- Median ----

    [Fact]
    public void Median_Empty_ReturnsNull() =>
        SiteData.Median([]).ShouldBeNull();

    [Fact]
    public void Median_Single_ReturnsValue() =>
        SiteData.Median([599]).ShouldBe(599);

    [Fact]
    public void Median_OddCountUnsorted_ReturnsMiddleValue() =>
        SiteData.Median([900, 100, 500]).ShouldBe(500);

    [Fact]
    public void Median_EvenCount_ReturnsMeanOfMiddleValues() =>
        SiteData.Median([400, 100, 200, 300]).ShouldBe(250);

    [Fact]
    public void Median_EvenCountHalfDollar_RoundsAwayFromZero() =>
        SiteData.Median([1, 2]).ShouldBe(2);

    [Fact]
    public void Median_LargeValues_DoNotOverflow() =>
        SiteData.Median([int.MaxValue, int.MaxValue]).ShouldBe(int.MaxValue);

    // ---- IsIndexable / Indexable ----

    [Theory]
    [InlineData(599, null, true)]
    [InlineData(null, 150, true)]
    [InlineData(599, 150, true)]
    [InlineData(null, null, false)]
    public void IsIndexable_PriceOrCountries_DecidesIndexing(int? price, int? countries, bool expected) =>
        SiteData.IsIndexable(price, countries).ShouldBe(expected);

    [Theory]
    [InlineData("acme", 599, null, true)]
    [InlineData("acme", null, 150, true)]
    [InlineData("acme", null, null, false)]
    [InlineData(null, 599, 150, false)]
    public void Indexable_Expression_RequiresSlugAndPriceOrCountries(string? slug, int? price, int? countries, bool expected) =>
        SiteData.Indexable.Compile()(new Provider { Name = "Acme", Slug = slug, BasePriceUsd = price, CountriesCovered = countries })
            .ShouldBe(expected);
}
