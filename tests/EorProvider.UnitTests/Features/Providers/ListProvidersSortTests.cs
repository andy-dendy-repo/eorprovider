using EorProvider.Api.Domain;
using EorProvider.Api.Features.Providers.ListProviders;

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
        var ordered = ListProvidersSort.Apply(Providers, sort);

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
    [InlineData("sources")]
    [InlineData("-sources")]
    public void Apply_UnknownSort_ReturnsNull(string sort) =>
        ListProvidersSort.Apply(Providers, sort).ShouldBeNull();

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    [InlineData("completeness")]
    [InlineData("-Countries")]
    public void IsKnown_WhitelistedOrBlank_ReturnsTrue(string? sort) =>
        ListProvidersSort.IsKnown(sort).ShouldBeTrue();

    [Theory]
    [InlineData("updated")]
    [InlineData("rating")]
    [InlineData("sources")]
    [InlineData("-sources")]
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
        var ordered = ListProvidersSort.Apply(ProvidersWithNulls, sort);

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

        var ordered = ListProvidersSort.Apply(providers, "-price");

        ordered.ShouldNotBeNull();
        ordered.Select(p => p.Id).ShouldBe([3, 5, 7]);
    }

    // ---- completeness ----

    // Beta: 6 provider fields + 2 published terms + 1 rating = 9; Alpha: price + 1 rating = 2; Gamma: nothing (and a NotPublished term) = 0.
    private static readonly IQueryable<Provider> ProvidersByCompleteness = new List<Provider>
    {
        new() { Id = 1, Name = "Gamma", Terms = [Term(TermStatus.NotPublished)] },
        new() { Id = 2, Name = "Alpha", BasePriceUsd = 399, Ratings = [Rating()] },
        new()
        {
            Id = 3, Name = "Beta", BasePriceUsd = 599, CountriesCovered = 150, FoundedYear = 2019, HeadquartersCountry = "US",
            EntityModel = EntityModel.OwnedEntities, OwnedEntities = 40, Terms = [Term(TermStatus.Charged), Term(TermStatus.None)],
            Ratings = [Rating()],
        },
    }.AsQueryable();

    [Theory]
    [InlineData("completeness", new[] { "Gamma", "Alpha", "Beta" })]
    [InlineData("-completeness", new[] { "Beta", "Alpha", "Gamma" })]
    [InlineData(" -Completeness ", new[] { "Beta", "Alpha", "Gamma" })]
    public void Apply_Completeness_OrdersByNumberOfPublishedFacts(string sort, string[] expected)
    {
        var ordered = ListProvidersSort.Apply(ProvidersByCompleteness, sort);

        ordered.ShouldNotBeNull();
        ordered.Select(p => p.Name).ShouldBe(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Apply_NoSort_OrdersByCompletenessDescending(string? sort)
    {
        var ordered = ListProvidersSort.Apply(ProvidersByCompleteness, sort);

        ordered.ShouldNotBeNull();
        ordered.Select(p => p.Name).ShouldBe(["Beta", "Alpha", "Gamma"]);
    }

    [Fact]
    public void Default_IsCompletenessDescending() =>
        ListProvidersSort.Default.ShouldBe("-completeness");

    [Fact]
    public void Completeness_AllProviderFields_CountsOnePointEach()
    {
        var provider = new Provider
        {
            Name = "Full",
            BasePriceUsd = 1,
            CountriesCovered = 1,
            FoundedYear = 2000,
            HeadquartersCountry = "DE",
            EntityModel = EntityModel.Partner,
            OwnedEntities = 0,
        };

        Score(provider).ShouldBe(6);
    }

    [Fact]
    public void Completeness_EmptyProvider_IsZero() =>
        Score(new Provider { Name = "Empty" }).ShouldBe(0);

    [Fact]
    public void Completeness_UnknownEntityModel_DoesNotCount() =>
        Score(new Provider { Name = "X", EntityModel = EntityModel.Unknown, OwnedEntities = 3 }).ShouldBe(1);

    [Fact]
    public void Completeness_NotPublishedTerms_DoNotCount()
    {
        var provider = new Provider
        {
            Name = "X",
            Terms = [Term(TermStatus.NotPublished), Term(TermStatus.NotPublished), Term(TermStatus.Offered)],
        };

        Score(provider).ShouldBe(1);
    }

    [Theory]
    [InlineData(TermStatus.Charged)]
    [InlineData(TermStatus.None)]
    [InlineData(TermStatus.Offered)]
    [InlineData(TermStatus.NotOffered)]
    public void Completeness_PublishedTermStatus_CountsOnePoint(TermStatus status) =>
        Score(new Provider { Name = "X", Terms = [Term(status)] }).ShouldBe(1);

    [Fact]
    public void Completeness_Ratings_CountOnePointEach() =>
        Score(new Provider { Name = "X", Ratings = [Rating(), Rating(), Rating()] }).ShouldBe(3);

    [Theory]
    [InlineData("completeness")]
    [InlineData("-completeness")]
    public void Apply_SameCompleteness_BreaksTieByNameThenId(string sort)
    {
        var providers = new List<Provider>
        {
            new() { Id = 9, Name = "Beta", FoundedYear = 2000 },
            new() { Id = 7, Name = "Same", BasePriceUsd = 100 },
            new() { Id = 3, Name = "Same", CountriesCovered = 10 },
            new() { Id = 5, Name = "Alpha", Ratings = [Rating()] },
        }.AsQueryable();

        var ordered = ListProvidersSort.Apply(providers, sort);

        ordered.ShouldNotBeNull();
        ordered.Select(p => p.Id).ShouldBe([5, 9, 3, 7]);
    }

    private static int Score(Provider provider) => ListProvidersSort.Completeness.Compile()(provider);

    private static ProviderTerm Term(TermStatus status) => new() { Kind = TermKind.Deposit, Status = status };

    private static ProviderRating Rating() => new() { Platform = RatingPlatform.G2, Score = 4.5m, ReviewCount = 10 };
}
