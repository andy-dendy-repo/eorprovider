using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Database;

namespace EorProvider.UnitTests.Domain;

public sealed class ServicePagesTests
{
    private static readonly ServicePage Cor = ServicePages.Find("contractor-of-record")!;

    [Fact]
    public void All_HasTheFourPagesInOrder() =>
        ServicePages.All.Select(p => p.Slug).ShouldBe(["employer-of-record", "contractor-of-record", "global-payroll", "peo"]);

    [Fact]
    public void All_SlugsAreSeededServices() =>
        ServicePages.All.ShouldAllBe(p => ServiceSeed.Slugs.Contains(p.Slug));

    [Theory]
    [InlineData("employer-of-record", ServiceKind.Eor, PricePeriod.PerEmployeeMonth)]
    [InlineData("contractor-of-record", ServiceKind.ContractorOfRecord, PricePeriod.PerContractorMonth)]
    [InlineData("global-payroll", ServiceKind.GlobalPayroll, PricePeriod.PerEmployeeMonth)]
    [InlineData("peo", ServiceKind.Peo, PricePeriod.PerEmployeeMonth)]
    public void Find_PageSlug_MapsToPriceServiceAndUnit(string slug, ServiceKind service, PricePeriod period)
    {
        var page = ServicePages.Find(slug).ShouldNotBeNull();

        (page.PriceService, page.PricePeriod, page.Path).ShouldBe((service, period, "/services/" + slug));
    }

    [Theory]
    [InlineData("employer-of-record", true)]
    [InlineData("contractor-of-record", false)]
    [InlineData("global-payroll", false)]
    [InlineData("peo", false)]
    public void UsesBasePrice_OnlyEmployerOfRecord(string slug, bool expected) =>
        ServicePages.Find(slug)!.UsesBasePrice.ShouldBe(expected);

    [Fact]
    public void UsesBasePrice_EorInAnotherUnit_False() =>
        new ServicePage("x", "X", ServiceKind.Eor, PricePeriod.PerContractorMonth).UsesBasePrice.ShouldBeFalse();

    [Fact]
    public void Find_UpperCase_ReturnsPage() =>
        ServicePages.Find("Global-Payroll").ShouldBeSameAs(ServicePages.Find("global-payroll"));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("eor")]
    [InlineData("Eor")]
    [InlineData("hris")]
    [InlineData("payroll")]
    public void Find_LegacyAliasOtherServiceOrUnknown_ReturnsNull(string? slug) =>
        ServicePages.Find(slug).ShouldBeNull();

    [Theory]
    [InlineData(0, false)]
    [InlineData(2, false)]
    [InlineData(3, true)]
    [InlineData(40, true)]
    public void IsIndexable_ProviderCount_TrueFromThree(int count, bool expected)
    {
        ServicePages.MinIndexableProviders.ShouldBe(3);
        ServicePages.IsIndexable(count).ShouldBe(expected);
    }

    // ---- ComparablePrice (compiled, run on in-memory rows) ----

    [Fact]
    public void ComparablePrice_GlobalPublishedInUnitWithUsd_Matches() =>
        Comparable(Price()).ShouldBeTrue();

    [Fact]
    public void ComparablePrice_UsdAmountWithoutConversion_Matches() =>
        Comparable(Price(p => { p.AmountUsdMinor = null; p.Currency = "USD"; })).ShouldBeTrue();

    [Fact]
    public void ComparablePrice_ConvertedOtherCurrency_Matches() =>
        Comparable(Price(p => p.Currency = "EUR")).ShouldBeTrue();

    [Fact]
    public void ComparablePrice_CountryPrice_Excluded() =>
        Comparable(Price(p => p.CountryCode = "DE")).ShouldBeFalse();

    [Theory]
    [InlineData(PriceStatus.QuoteOnly)]
    [InlineData(PriceStatus.NotDisclosed)]
    public void ComparablePrice_NotPublished_Excluded(PriceStatus status) =>
        Comparable(Price(p => p.Status = status)).ShouldBeFalse();

    [Theory]
    [InlineData(PricePeriod.PerEmployeeMonth)]
    [InlineData(PricePeriod.PercentOfPayout)]
    public void ComparablePrice_OtherUnit_Excluded(PricePeriod period) =>
        Comparable(Price(p => p.Period = period)).ShouldBeFalse();

    [Fact]
    public void ComparablePrice_OtherService_Excluded() =>
        Comparable(Price(p => p.Service = ServiceKind.Eor)).ShouldBeFalse();

    [Fact]
    public void ComparablePrice_OtherCurrencyWithoutConversion_Excluded() =>
        Comparable(Price(p => { p.AmountUsdMinor = null; p.Currency = "EUR"; })).ShouldBeFalse();

    // ---- Offering ----

    [Fact]
    public void Offering_ProviderWithSlugAndService_Matches() =>
        Offers(new Provider { Name = "A", Slug = "a", Services = [Offer("contractor-of-record")] }).ShouldBeTrue();

    [Fact]
    public void Offering_ProviderWithoutSlug_Excluded() =>
        Offers(new Provider { Name = "A", Services = [Offer("contractor-of-record")] }).ShouldBeFalse();

    [Fact]
    public void Offering_ProviderWithOtherService_Excluded() =>
        Offers(new Provider { Name = "A", Slug = "a", Services = [Offer("employer-of-record")] }).ShouldBeFalse();

    [Fact]
    public void Offering_ProviderWithoutServices_Excluded() =>
        Offers(new Provider { Name = "A", Slug = "a" }).ShouldBeFalse();

    private static bool Comparable(ProviderPrice price) => ServicePages.ComparablePrice(Cor).Compile()(price);

    private static bool Offers(Provider provider) => ServicePages.Offering(Cor).Compile()(provider);

    /// <summary>A provider-service link with its <see cref="Service"/> loaded, as the query sees it (Offering filters on the slug).</summary>
    private static ProviderService Offer(string slug) =>
        new() { ServiceId = ServiceSeed.Id(slug), Service = new Service { Id = ServiceSeed.Id(slug), Slug = slug, Name = slug } };

    private static ProviderPrice Price(Action<ProviderPrice>? change = null)
    {
        var price = new ProviderPrice
        {
            Service = ServiceKind.ContractorOfRecord,
            Status = PriceStatus.Published,
            Period = PricePeriod.PerContractorMonth,
            AmountMinor = 10000,
            Currency = "USD",
            AmountUsdMinor = 10000,
        };
        change?.Invoke(price);
        return price;
    }
}
