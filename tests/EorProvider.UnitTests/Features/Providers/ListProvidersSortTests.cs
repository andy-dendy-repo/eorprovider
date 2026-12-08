using EorProvider.Api.Features.Providers.ListProviders;
using EorProvider.Api.Infrastructure.Database.Entities;

namespace EorProvider.UnitTests.Features.Providers;

public sealed class ListProvidersSortTests
{
    private static readonly IQueryable<Provider> Providers = new List<Provider>
    {
        new() { Id = 1, Name = "Beta", Website = "https://beta.example", BasePriceUsd = 599, CountriesCovered = 150 },
        new() { Id = 2, Name = "Alpha", Website = "https://alpha.example", BasePriceUsd = 399, CountriesCovered = 100 },
        new() { Id = 3, Name = "Gamma", Website = "https://gamma.example", BasePriceUsd = 399, CountriesCovered = 180 },
    }.AsQueryable();

    [Theory]
    [InlineData(null, new[] { "Alpha", "Beta", "Gamma" })]
    [InlineData("", new[] { "Alpha", "Beta", "Gamma" })]
    [InlineData(" Price ", new[] { "Alpha", "Gamma", "Beta" })]
    [InlineData("-price", new[] { "Beta", "Alpha", "Gamma" })]
    [InlineData("countries", new[] { "Gamma", "Beta", "Alpha" })]
    public void Apply_KnownSort_OrdersProviders(string? sort, string[] expected)
    {
        var ordered = ListProvidersSort.Apply(Providers, sort);

        ordered.ShouldNotBeNull();
        ordered.Select(p => p.Name).ShouldBe(expected);
    }

    [Theory]
    [InlineData("name; DROP TABLE providers")]
    [InlineData("unknown")]
    public void Apply_UnknownSort_ReturnsNull(string sort) =>
        ListProvidersSort.Apply(Providers, sort).ShouldBeNull();

    private static readonly IQueryable<Provider> ProvidersWithNulls = new List<Provider>
    {
        new() { Id = 1, Name = "Alpha", BasePriceUsd = null, CountriesCovered = null },
        new() { Id = 2, Name = "Beta", BasePriceUsd = 599, CountriesCovered = 150 },
        new() { Id = 3, Name = "Gamma", BasePriceUsd = 399, CountriesCovered = 180 },
        new() { Id = 4, Name = "Delta", BasePriceUsd = null, CountriesCovered = null },
    }.AsQueryable();

    [Theory]
    [InlineData("price", new[] { "Gamma", "Beta", "Alpha", "Delta" })]
    [InlineData("-price", new[] { "Beta", "Gamma", "Alpha", "Delta" })]
    [InlineData("countries", new[] { "Gamma", "Beta", "Alpha", "Delta" })]
    public void Apply_MissingValues_PutsThemLastByName(string sort, string[] expected)
    {
        var ordered = ListProvidersSort.Apply(ProvidersWithNulls, sort);

        ordered.ShouldNotBeNull();
        ordered.Select(p => p.Name).ShouldBe(expected);
    }
}
