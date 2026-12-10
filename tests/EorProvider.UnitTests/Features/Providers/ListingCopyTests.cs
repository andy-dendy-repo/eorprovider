using EorProvider.Api.Features.Providers.ListProviders;
using EorProvider.Api.Infrastructure.Database;

namespace EorProvider.UnitTests.Features.Providers;

public sealed class ListingCopyTests
{
    private static readonly DateOnly Updated = new(2026, 12, 8);

    private static readonly SiteStats Empty = new(0, 0, null, null, null, null);
    private static readonly SiteStats OnePriced = new(1, 1, 500, 500, 500, Updated);
    private static readonly SiteStats ManyPriced = new(412, 3, 1200, 199, 2500, Updated);
    private static readonly SiteStats ManyUnpriced = new(3, 0, null, null, null, Updated);

    // ---- Lead ----

    [Fact]
    public void Lead_NoProviders_SaysNoneListed() =>
        ListingCopy.Lead(Empty).ShouldBe("No EOR providers are listed yet.");

    [Fact]
    public void Lead_OneProvider_UsesSingular() =>
        ListingCopy.Lead(OnePriced).ShouldBe(
            "1 EOR provider compared on published price, country coverage and entity model. " +
            "Median published price $500 per employee per month (from 1 provider that publishes a price). Data updated 8 Dec 2026.");

    [Fact]
    public void Lead_ManyProviders_UsesPluralAndFormattedMedian() =>
        ListingCopy.Lead(ManyPriced).ShouldBe(
            "412 EOR providers compared on published price, country coverage and entity model. " +
            "Median published price $1,200 per employee per month (from 3 providers that publish a price). Data updated 8 Dec 2026.");

    [Fact]
    public void Lead_NoPrices_OmitsMedian() =>
        ListingCopy.Lead(ManyUnpriced).ShouldBe(
            "3 EOR providers compared on published price, country coverage and entity model. Data updated 8 Dec 2026.");

    // ---- Description ----

    [Fact]
    public void Description_NoProviders_OmitsCountAndMedian() =>
        ListingCopy.Description(Empty).ShouldBe(
            "Compare Employer of Record (EOR) providers on published price, country coverage and entity model. Every figure is sourced and dated.");

    [Fact]
    public void Description_WithMedian_IncludesCountAndMedian() =>
        ListingCopy.Description(ManyPriced).ShouldBe(
            "Compare 412 Employer of Record (EOR) providers on published price, country coverage and entity model. Median published price: $1,200/employee/month.");

    [Theory]
    [InlineData(0, null)]
    [InlineData(1, 1)]
    [InlineData(99999, 99999)]
    public void Description_AnyStats_IsAtMost160Characters(int count, int? median) =>
        ListingCopy.Description(new SiteStats(count, count, median, median, median, Updated)).Length.ShouldBeLessThanOrEqualTo(160);

    // ---- Title ----

    [Fact]
    public void Title_NoProviders_OmitsCount() =>
        ListingCopy.Title(0).ShouldBe("EOR providers compared: price and coverage | EOR Provider");

    [Fact]
    public void Title_ManyProviders_StartsWithCount() =>
        ListingCopy.Title(412).ShouldBe("412 EOR providers compared: price and coverage | EOR Provider");

    // ---- Faq ----

    [Fact]
    public void Faq_NoData_OnlyAsksWhatAnEorIs()
    {
        var faq = ListingCopy.Faq(Empty, []);

        faq.ShouldHaveSingleItem().ShouldBe(new ListingFaq(ListingCopy.WhatIsQuestion, ListingCopy.WhatIsAnswer));
    }

    [Fact]
    public void Faq_PricesAndLeaders_AsksCostCoverageThenWhatIs()
    {
        var faq = ListingCopy.Faq(ManyPriced, [new CoverageLeader("A", "a", 150)]);

        faq.Select(f => f.Question).ShouldBe([ListingCopy.CostQuestion, ListingCopy.CoverageQuestion, ListingCopy.WhatIsQuestion]);
    }

    [Fact]
    public void Faq_ManyPriced_CostAnswerHasMedianRangeAndDate() =>
        ListingCopy.Faq(ManyPriced, [])[0].Answer.ShouldBe(
            "Across 3 providers that publish an EOR price, the median is $1,200 per employee per month, ranging from $199 to $2,500 (data updated 8 Dec 2026).");

    [Fact]
    public void Faq_OnePriced_CostAnswerUsesSingular() =>
        ListingCopy.Faq(OnePriced, [])[0].Answer.ShouldStartWith("Across 1 provider that publishes an EOR price, the median is $500");

    [Fact]
    public void Faq_PricedWithoutDate_CostAnswerOmitsDate() =>
        ListingCopy.Faq(OnePriced with { LastUpdated = null }, [])[0].Answer.ShouldNotContain("data updated");

    [Fact]
    public void Faq_Leaders_CoverageEntryCarriesLeadersForLinks()
    {
        CoverageLeader[] leaders = [new("A", "a", 150), new("B", null, 120)];

        var coverage = ListingCopy.Faq(Empty, leaders).Single(f => f.Question == ListingCopy.CoverageQuestion);

        coverage.CoverageLeaders.ShouldBe(leaders);
        coverage.Answer.ShouldBe(ListingCopy.CoverageAnswer(leaders));
    }

    // ---- CoverageAnswer ----

    [Fact]
    public void CoverageAnswer_OneLeaderWithOneCountry_UsesSingular() =>
        ListingCopy.CoverageAnswer([new CoverageLeader("A", "a", 1)])
            .ShouldBe("Most countries covered, as published by the providers: A (1 country).");

    [Fact]
    public void CoverageAnswer_TwoLeaders_JoinsWithAnd() =>
        ListingCopy.CoverageAnswer([new CoverageLeader("A", "a", 150), new CoverageLeader("B", "b", 120)])
            .ShouldBe("Most countries covered, as published by the providers: A (150 countries) and B (120 countries).");

    [Fact]
    public void CoverageAnswer_ThreeLeaders_JoinsWithCommasAndAnd() =>
        ListingCopy.CoverageAnswer([new CoverageLeader("A", "a", 150), new CoverageLeader("B", "b", 120), new CoverageLeader("C", null, 100)])
            .ShouldBe("Most countries covered, as published by the providers: A (150 countries), B (120 countries) and C (100 countries).");
}
