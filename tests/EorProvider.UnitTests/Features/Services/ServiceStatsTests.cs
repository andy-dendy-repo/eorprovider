using EorProvider.Api.Domain;
using EorProvider.Api.Features.Services.GetService;

namespace EorProvider.UnitTests.Features.Services;

public sealed class ServiceStatsTests
{
    private static readonly DateTimeOffset Nov1 = new(2026, 11, 1, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void From_NoProviders_AllNumbersAndDateNull() =>
        ServiceStats.From([]).ShouldBe(new ServiceStats(0, 0, null, null, null, null));

    [Fact]
    public void From_ProvidersWithoutPrices_CountsThemWithNullPrices() =>
        ServiceStats.From([Row("a", null, Nov1), Row("b", null, Nov1)])
            .ShouldBe(new ServiceStats(2, 0, null, null, null, new DateOnly(2026, 11, 1)));

    [Fact]
    public void From_OnePrice_MinMedianAndMaxAreThatPrice() =>
        ServiceStats.From([Row("a", 599, Nov1), Row("b", null, Nov1)])
            .ShouldBe(new ServiceStats(2, 1, 599, 599, 599, new DateOnly(2026, 11, 1)));

    [Fact]
    public void From_TwoPrices_MedianIsMidpointRoundedAwayFromZero()
    {
        var stats = ServiceStats.From([Row("a", 100, Nov1), Row("b", 201, Nov1)]);

        (stats.MinPriceUsd, stats.MedianPriceUsd, stats.MaxPriceUsd).ShouldBe((100, 151, 201));
    }

    [Fact]
    public void From_OddPriceCountInAnyOrder_MedianIsMiddleValue()
    {
        var stats = ServiceStats.From([Row("a", 400, Nov1), Row("b", 100, Nov1), Row("c", null, Nov1), Row("d", 231, Nov1)]);

        stats.ShouldBe(new ServiceStats(4, 3, 100, 231, 400, new DateOnly(2026, 11, 1)));
    }

    [Fact]
    public void From_EvenPriceCount_MedianAveragesTheTwoMiddleValues() =>
        ServiceStats.From([Row("a", 100, Nov1), Row("b", 200, Nov1), Row("c", 400, Nov1), Row("d", 1000, Nov1)])
            .MedianPriceUsd.ShouldBe(300);

    [Fact]
    public void From_SeveralUpdateDates_DataDateIsLatestUtcDate()
    {
        // 23:30 at -05:00 is already the next day in UTC.
        var late = new DateTimeOffset(2026, 11, 20, 23, 30, 0, TimeSpan.FromHours(-5));

        ServiceStats.From([Row("a", 100, Nov1), Row("b", null, late)]).DataDate.ShouldBe(new DateOnly(2026, 11, 21));
    }

    [Fact]
    public void From_Null_Throws() =>
        Should.Throw<ArgumentNullException>(() => ServiceStats.From(null!));

    private static ServiceProviderRow Row(string slug, int? price, DateTimeOffset updated) =>
        new(slug, slug.ToUpperInvariant(), price, null, null, null, EntityModel.Unknown, updated);
}
