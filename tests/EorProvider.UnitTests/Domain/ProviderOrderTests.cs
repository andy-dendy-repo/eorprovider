using EorProvider.Api.Domain;

namespace EorProvider.UnitTests.Domain;

public sealed class ProviderOrderTests
{
    [Fact]
    public void InEditorsOrder_SortOrderSet_LowerFirst()
    {
        var providers = Providers(
            new() { Id = 1, Name = "Alpha", SortOrder = 30 },
            new() { Id = 2, Name = "Beta", SortOrder = 10 },
            new() { Id = 3, Name = "Gamma", SortOrder = 20 });

        providers.InEditorsOrder().Select(p => p.Name).ShouldBe(["Beta", "Gamma", "Alpha"]);
    }

    [Fact]
    public void InEditorsOrder_NullSortOrder_GoesAfterNumberedProviders()
    {
        var providers = Providers(
            new() { Id = 1, Name = "Alpha", SortOrder = null },
            new() { Id = 2, Name = "Beta", SortOrder = 10_000 },
            new() { Id = 3, Name = "Gamma", SortOrder = 0 });

        providers.InEditorsOrder().Select(p => p.Name).ShouldBe(["Gamma", "Beta", "Alpha"]);
    }

    [Fact]
    public void InEditorsOrder_SameSortOrder_BreaksTieByName()
    {
        var providers = Providers(
            new() { Id = 1, Name = "Gamma", SortOrder = 5 },
            new() { Id = 2, Name = "Alpha", SortOrder = 5 },
            new() { Id = 3, Name = "Beta", SortOrder = 1 });

        providers.InEditorsOrder().Select(p => p.Name).ShouldBe(["Beta", "Alpha", "Gamma"]);
    }

    [Fact]
    public void InEditorsOrder_SeveralWithoutSortOrder_OrdersThemByName()
    {
        var providers = Providers(
            new() { Id = 1, Name = "Delta" },
            new() { Id = 2, Name = "Bravo" },
            new() { Id = 3, Name = "Charlie", SortOrder = 7 });

        providers.InEditorsOrder().Select(p => p.Name).ShouldBe(["Charlie", "Bravo", "Delta"]);
    }

    [Fact]
    public void InEditorsOrder_SameSortOrderAndName_BreaksTieById()
    {
        var providers = Providers(
            new() { Id = 7, Name = "Same", SortOrder = 1 },
            new() { Id = 3, Name = "Same", SortOrder = 1 },
            new() { Id = 5, Name = "Same", SortOrder = 1 });

        providers.InEditorsOrder().Select(p => p.Id).ShouldBe([3, 5, 7]);
    }

    [Fact]
    public void InEditorsOrder_Data_DoesNotAffectOrder()
    {
        // The removed completeness/price sorts would put Zeta (all facts, cheapest) first.
        var providers = Providers(
            new() { Id = 1, Name = "Zeta", BasePriceUsd = 1, CountriesCovered = 200, FoundedYear = 2000, HeadquartersCountry = "US" },
            new() { Id = 2, Name = "Alpha" });

        providers.InEditorsOrder().Select(p => p.Name).ShouldBe(["Alpha", "Zeta"]);
    }

    [Fact]
    public void InEditorsOrder_Null_Throws() =>
        Should.Throw<ArgumentNullException>(() => ProviderOrder.InEditorsOrder(null!));

    private static IQueryable<Provider> Providers(params Provider[] providers) => providers.AsQueryable();
}
