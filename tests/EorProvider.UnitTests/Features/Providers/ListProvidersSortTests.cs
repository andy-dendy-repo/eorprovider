using EorProvider.Api.Features.Providers.ListProviders;

namespace EorProvider.UnitTests.Features.Providers;

public sealed class ListProvidersSortTests
{
    [Theory]
    [InlineData(null, "name ASC")]
    [InlineData("", "name ASC")]
    [InlineData(" Price ", "base_price_usd ASC, name ASC")]
    [InlineData("-price", "base_price_usd DESC, name ASC")]
    [InlineData("countries", "countries_covered DESC, name ASC")]
    public void TryGetOrderBy_KnownSort_ReturnsWhitelistedClause(string? sort, string expected)
    {
        ListProvidersSort.TryGetOrderBy(sort, out var orderBy).ShouldBeTrue();
        orderBy.ShouldBe(expected);
    }

    [Theory]
    [InlineData("name; DROP TABLE providers")]
    [InlineData("unknown")]
    public void TryGetOrderBy_UnknownSort_ReturnsFalse(string sort)
    {
        ListProvidersSort.TryGetOrderBy(sort, out var orderBy).ShouldBeFalse();
        orderBy.ShouldBeNull();
    }
}
