using EorProvider.Api.Domain;

namespace EorProvider.UnitTests.Domain;

public sealed class ProviderTests
{
    [Theory]
    [InlineData(599, null, true)]
    [InlineData(null, 150, true)]
    [InlineData(599, 150, true)]
    [InlineData(null, null, false)]
    public void IsIndexable_PriceOrCountries_DecidesIndexing(int? price, int? countries, bool expected) =>
        Provider.IsIndexable(price, countries).ShouldBe(expected);

    [Theory]
    [InlineData("acme", 599, null, true)]
    [InlineData("acme", null, 150, true)]
    [InlineData("acme", null, null, false)]
    [InlineData(null, 599, 150, false)]
    public void Indexable_Expression_RequiresSlugAndPriceOrCountries(string? slug, int? price, int? countries, bool expected) =>
        Provider.Indexable.Compile()(new Provider { Name = "Acme", Slug = slug, BasePriceUsd = price, CountriesCovered = countries })
            .ShouldBe(expected);
}
