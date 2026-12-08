using EorProvider.Api.Features.Providers.ListProviders;
using EorProvider.Api.Infrastructure.Database.Entities;

namespace EorProvider.UnitTests.Features.Providers;

public sealed class ListProvidersSortTests
{
    private static readonly IQueryable<Provider> Providers = new List<Provider>
    {
        new() { Id = 1, Name = "Beta", Website = "https://beta.example", BasePriceUsd = 599, CountriesCovered = 150, FoundedYear = 2019 },
        new() { Id = 2, Name = "Alpha", Website = "https://alpha.example", BasePriceUsd = 399, CountriesCovered = 100, FoundedYear = 2012 },
        new() { Id = 3, Name = "Gamma", Website = "https://gamma.example", BasePriceUsd = 399, CountriesCovered = 180, FoundedYear = 2020 },
    }.AsQueryable();

    [Theory]
    [InlineData(null, new[] { "Alpha", "Beta", "Gamma" })]
    [InlineData("", new[] { "Alpha", "Beta", "Gamma" })]
    [InlineData("name", new[] { "Alpha", "Beta", "Gamma" })]
    [InlineData("-name", new[] { "Gamma", "Beta", "Alpha" })]
    [InlineData(" Price ", new[] { "Alpha", "Gamma", "Beta" })]
    [InlineData("-price", new[] { "Beta", "Alpha", "Gamma" })]
    [InlineData("countries", new[] { "Alpha", "Beta", "Gamma" })]
    [InlineData("-countries", new[] { "Gamma", "Beta", "Alpha" })]
    [InlineData("founded", new[] { "Alpha", "Beta", "Gamma" })]
    [InlineData("-FOUNDED", new[] { "Gamma", "Beta", "Alpha" })]
    public void Apply_KnownSort_OrdersProviders(string? sort, string[] expected)
    {
        var ordered = ListProvidersSort.Apply(Providers, sort, NoItems);

        ordered.ShouldNotBeNull();
        ordered.Select(p => p.Name).ShouldBe(expected);
    }

    [Theory]
    [InlineData("name; DROP TABLE providers")]
    [InlineData("unknown")]
    [InlineData("updated")]
    [InlineData("-updated")]
    [InlineData("-")]
    [InlineData("--price")]
    [InlineData("+price")]
    public void Apply_UnknownSort_ReturnsNull(string sort) =>
        ListProvidersSort.Apply(Providers, sort, NoItems).ShouldBeNull();

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    [InlineData("sources")]
    [InlineData("-Countries")]
    public void IsKnown_WhitelistedOrBlank_ReturnsTrue(string? sort) =>
        ListProvidersSort.IsKnown(sort).ShouldBeTrue();

    [Theory]
    [InlineData("updated")]
    [InlineData("rating")]
    public void IsKnown_NotWhitelisted_ReturnsFalse(string sort) =>
        ListProvidersSort.IsKnown(sort).ShouldBeFalse();

    private static readonly IQueryable<Provider> ProvidersWithNulls = new List<Provider>
    {
        new() { Id = 1, Name = "Alpha", BasePriceUsd = null, CountriesCovered = null, FoundedYear = null },
        new() { Id = 2, Name = "Beta", BasePriceUsd = 599, CountriesCovered = 150, FoundedYear = 2019 },
        new() { Id = 3, Name = "Gamma", BasePriceUsd = 399, CountriesCovered = 180, FoundedYear = 2012 },
        new() { Id = 4, Name = "Delta", BasePriceUsd = null, CountriesCovered = null, FoundedYear = null },
    }.AsQueryable();

    [Theory]
    [InlineData("price", new[] { "Gamma", "Beta", "Alpha", "Delta" })]
    [InlineData("-price", new[] { "Beta", "Gamma", "Alpha", "Delta" })]
    [InlineData("countries", new[] { "Beta", "Gamma", "Alpha", "Delta" })]
    [InlineData("-countries", new[] { "Gamma", "Beta", "Alpha", "Delta" })]
    [InlineData("founded", new[] { "Gamma", "Beta", "Alpha", "Delta" })]
    [InlineData("-founded", new[] { "Beta", "Gamma", "Alpha", "Delta" })]
    public void Apply_MissingValues_PutsThemLastByName(string sort, string[] expected)
    {
        var ordered = ListProvidersSort.Apply(ProvidersWithNulls, sort, NoItems);

        ordered.ShouldNotBeNull();
        ordered.Select(p => p.Name).ShouldBe(expected);
    }

    [Fact]
    public void Apply_SameNameAndValue_BreaksTieById()
    {
        var providers = new List<Provider>
        {
            new() { Id = 7, Name = "Same", BasePriceUsd = 100 },
            new() { Id = 3, Name = "Same", BasePriceUsd = 100 },
            new() { Id = 5, Name = "Same", BasePriceUsd = 100 },
        }.AsQueryable();

        var ordered = ListProvidersSort.Apply(providers, "-price", NoItems);

        ordered.ShouldNotBeNull();
        ordered.Select(p => p.Id).ShouldBe([3, 5, 7]);
    }

    private static readonly IQueryable<SourceItem> SourceItems = new List<SourceItem>
    {
        Item(1), Item(1), Item(3), Item(3), Item(3), Item(null),
    }.AsQueryable();

    [Theory]
    [InlineData("sources", new[] { "Alpha", "Beta", "Gamma" })]
    [InlineData("-sources", new[] { "Gamma", "Beta", "Alpha" })]
    public void Apply_SourcesWithItems_OrdersByItemCount(string sort, string[] expected)
    {
        var ordered = ListProvidersSort.Apply(Providers, sort, SourceItems);

        ordered.ShouldNotBeNull();
        ordered.Select(p => p.Name).ShouldBe(expected);
    }

    [Theory]
    [InlineData("sources")]
    [InlineData("-sources")]
    public void Apply_SourcesWithoutItems_FallsBackToName(string sort)
    {
        var ordered = ListProvidersSort.Apply(Providers, sort, NoItems);

        ordered.ShouldNotBeNull();
        ordered.Select(p => p.Name).ShouldBe(["Alpha", "Beta", "Gamma"]);
    }

    private static readonly IQueryable<SourceItem> NoItems = Enumerable.Empty<SourceItem>().AsQueryable();

    private static SourceItem Item(int? providerId) =>
        new() { Url = $"https://source.example/{Guid.NewGuid():N}", ContentHash = "hash", ProviderId = providerId };
}
