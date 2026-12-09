using EorProvider.Api.Features.Providers.GetProvider;

namespace EorProvider.UnitTests.Features.Providers;

public sealed class PriceGroupsTests
{
    // ---- merging ----

    [Fact]
    public void Build_IdenticalCountryRowsWithDifferentPlans_MergeIntoOneGroup()
    {
        var groups = PriceGroups.Build(
        [
            Price(country: "DE", plan: "Core"),
            Price(country: "FR", plan: "Growth"),
            Price(country: "ES", plan: null),
        ]);

        var group = groups.ShouldHaveSingleItem();
        group.ShouldSatisfyAllConditions(
            () => group.Service.ShouldBe("Eor"),
            () => group.PriceText.ShouldBe("599 USD per employee per month"),
            () => group.Billing.ShouldBe("Monthly"),
            () => group.IsGlobal.ShouldBeFalse(),
            () => group.Countries.ShouldBe(["France", "Germany", "Spain"]));
    }

    [Fact]
    public void Build_IdenticalGlobalRows_MergeIntoOneGlobalGroupWithNoCountries()
    {
        var group = PriceGroups.Build([Price(plan: "Core"), Price(plan: "Growth")]).ShouldHaveSingleItem();

        group.IsGlobal.ShouldBeTrue();
        group.Countries.ShouldBeEmpty();
    }

    public static TheoryData<string> KeyFields() =>
        ["Service", "Status", "AmountMinor", "Currency", "Period", "Billing", "IsStartingPrice"];

    [Theory]
    [MemberData(nameof(KeyFields))]
    public void Build_RowsDifferingInOneKeyField_SplitIntoTwoGroups(string field)
    {
        var first = Price(country: "DE");
        var second = field switch
        {
            "Service" => first with { Service = "GlobalPayroll" },
            "Status" => first with { Status = "QuoteOnly" },
            "AmountMinor" => first with { AmountMinor = 69900 },
            "Currency" => first with { Currency = "EUR" },
            "Period" => first with { Period = "PerContractorMonth" },
            "Billing" => first with { Billing = "Annual" },
            "IsStartingPrice" => first with { IsStartingPrice = true },
            _ => throw new ArgumentOutOfRangeException(nameof(field), field, null),
        };

        PriceGroups.Build([first, second with { CountryCode = "FR", CountryName = "France" }]).Count.ShouldBe(2);
    }

    [Fact]
    public void Build_RowsDifferingOnlyInAmountUsdMinor_Merge() =>
        PriceGroups.Build([Price(country: "DE", usd: 59900), Price(country: "FR", usd: 64000)]).ShouldHaveSingleItem();

    [Fact]
    public void Build_RowsDifferingOnlyInAsStated_MergeAndUseStructuredText()
    {
        var de = Price(country: "DE", asStated: "$599 /mo (Standard plan)");
        var group = PriceGroups.Build([de, Price(country: "FR", asStated: "599 dollars a month")]).ShouldHaveSingleItem();

        group.PriceText.ShouldBe(ProviderCopy.PriceText(de with { AsStated = null }));
        group.PriceText.ShouldNotContain("Standard");
    }

    [Fact]
    public void Build_RowsSharingAsStated_KeepVendorWording()
    {
        var group = PriceGroups.Build(
        [
            Price(country: "DE", asStated: "$599 /mo"),
            Price(country: "FR", asStated: "$599 /mo"),
        ]).ShouldHaveSingleItem();

        group.PriceText.ShouldBe("$599 /mo");
    }

    // ---- global vs country ----

    [Fact]
    public void Build_GlobalAndCountryRowWithSamePrice_StayInSeparateGroups()
    {
        var groups = PriceGroups.Build([Price(), Price(country: "DE")]);

        groups.Select(g => g.IsGlobal).ShouldBe([true, false]);
    }

    [Fact]
    public void Build_GlobalRowsAfterCountryRowsInInput_ComeFirstInInputOrder()
    {
        var groups = PriceGroups.Build(
        [
            Price(country: "DE"),
            Price(service: "GlobalPayroll", amount: 2900),
            Price(amount: 39900),
        ]);

        groups.Select(g => (g.IsGlobal, g.Service, g.PriceText)).ShouldBe(
        [
            (true, "GlobalPayroll", "29 USD per employee per month"),
            (true, "Eor", "399 USD per employee per month"),
            (false, "Eor", "599 USD per employee per month"),
        ]);
    }

    // ---- country group ordering ----

    [Fact]
    public void Build_CountryGroups_OrderedByServiceFirstAppearance()
    {
        var groups = PriceGroups.Build(
        [
            Price(service: "GlobalPayroll", country: "DE"),
            Price(service: "Eor", country: "FR"),
            Price(service: "Eor", country: "ES"),
            Price(service: "GlobalPayroll", country: "IT", amount: 100),
        ]);

        groups.Select(g => g.Service).ShouldBe(["GlobalPayroll", "GlobalPayroll", "Eor"]);
    }

    [Fact]
    public void Build_CountryGroupsOfSameService_OrderedByCountryCountDescending()
    {
        var groups = PriceGroups.Build(
        [
            Price(country: "DE", amount: 10000),
            Price(country: "FR", amount: 90000),
            Price(country: "ES", amount: 90000),
        ]);

        groups.Select(g => g.Countries.Count).ShouldBe([2, 1]);
    }

    [Fact]
    public void Build_CountryGroupsWithSameCount_OrderedByPriceAscending()
    {
        var groups = PriceGroups.Build(
        [
            Price(country: "DE", amount: 90000),
            Price(country: "FR", amount: 10000),
        ]);

        groups.Select(g => g.Countries[0]).ShouldBe(["France", "Germany"]);
    }

    [Fact]
    public void Build_CountryGroupsWithSameCount_PriceOrderPrefersUsdAmount()
    {
        // Germany has the smaller AmountMinor but the larger USD amount: the USD amount decides.
        var groups = PriceGroups.Build(
        [
            Price(country: "DE", amount: 30000, currency: "EUR", usd: 80000),
            Price(country: "FR", amount: 60000, currency: "USD", usd: 60000),
        ]);

        groups.Select(g => g.Countries[0]).ShouldBe(["France", "Germany"]);
    }

    [Fact]
    public void Build_CountryGroupsWithSameCount_UnpricedGroupsLast()
    {
        var groups = PriceGroups.Build(
        [
            Price(country: "DE", status: "QuoteOnly", amount: null),
            Price(country: "FR", amount: 90000),
        ]);

        groups.Select(g => g.Countries[0]).ShouldBe(["France", "Germany"]);
    }

    // ---- countries inside a group ----

    [Fact]
    public void Build_CountryWithoutName_FallsBackToCodeAndSortsWithNames()
    {
        var group = PriceGroups.Build(
        [
            Price(country: "ZZ", countryName: null),
            Price(country: "DE"),
            Price(country: "AT", countryName: "Austria"),
        ]).ShouldHaveSingleItem();

        group.Countries.ShouldBe(["Austria", "Germany", "ZZ"]);
    }

    [Fact]
    public void Build_SameCountryTwiceInGroup_ListedOnce()
    {
        var group = PriceGroups.Build(
        [
            Price(country: "DE", plan: "Core"),
            Price(country: "DE", plan: "Growth"),
            Price(country: "FR"),
        ]).ShouldHaveSingleItem();

        group.Countries.ShouldBe(["France", "Germany"]);
    }

    [Fact]
    public void Build_NonAsciiCountryName_SortsByCultureNotOrdinal()
    {
        var group = PriceGroups.Build(
        [
            Price(country: "BE", countryName: "Belgium"),
            Price(country: "AX", countryName: "Åland Islands"),
        ]).ShouldHaveSingleItem();

        group.Countries.ShouldBe(["Åland Islands", "Belgium"]);
    }

    // ---- edges ----

    [Fact]
    public void Build_EmptyInput_ReturnsEmpty() => PriceGroups.Build([]).ShouldBeEmpty();

    [Fact]
    public void Build_Null_Throws() => Should.Throw<ArgumentNullException>(() => PriceGroups.Build(null!));

    private static readonly Dictionary<string, string> Names = new(StringComparer.Ordinal)
    {
        ["DE"] = "Germany",
        ["FR"] = "France",
        ["ES"] = "Spain",
        ["IT"] = "Italy",
    };

    /// <summary>A published 599 USD per-employee-month EOR price, monthly billing; global unless <paramref name="country"/> is set.</summary>
    private static ProviderPriceDetails Price(
        string service = "Eor",
        string? country = null,
        string? countryName = "",
        string? plan = null,
        string status = "Published",
        long? amount = 59900,
        string? currency = "USD",
        long? usd = null,
        string? asStated = null) =>
        new(
            service,
            plan,
            country,
            country is null ? null : countryName == "" ? Names[country] : countryName,
            status,
            amount,
            currency,
            usd,
            "PerEmployeeMonth",
            "Monthly",
            false,
            asStated,
            "https://vendor.example/pricing",
            new DateOnly(2026, 11, 1));
}
