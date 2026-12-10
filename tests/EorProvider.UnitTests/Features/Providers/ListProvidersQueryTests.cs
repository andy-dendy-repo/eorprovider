using EorProvider.Api.Domain;
using EorProvider.Api.Features.Providers.ListProviders;
using EorProvider.Api.Infrastructure.Database;

namespace EorProvider.UnitTests.Features.Providers;

public sealed class ListProvidersQueryTests
{
    private static readonly ListProvidersRequest Empty = new(
        Q: null, Country: null, OwnedEntity: null, Service: null, EntityModel: null, MinPrice: null, MaxPrice: null,
        HasPrice: null, MinCountries: null, Sort: null, Page: null, PageSize: null);

    private static ListProvidersFilter ParseOk(ListProvidersRequest request)
    {
        var (filter, errors) = ListProvidersQuery.Parse(request);
        errors.ShouldBeEmpty();
        filter.ShouldNotBeNull();
        return filter;
    }

    private static Dictionary<string, string[]> ParseErrors(ListProvidersRequest request)
    {
        var (filter, errors) = ListProvidersQuery.Parse(request);
        filter.ShouldBeNull();
        return errors;
    }

    // ---- defaults ----

    [Fact]
    public void Parse_NoParameters_ReturnsDefaults()
    {
        var filter = ParseOk(Empty);

        filter.Text.ShouldBeNull();
        filter.Countries.ShouldBeEmpty();
        filter.OwnedEntity.ShouldBeFalse();
        filter.Services.ShouldBeEmpty();
        filter.EntityModels.ShouldBeEmpty();
        filter.MinPrice.ShouldBeNull();
        filter.MaxPrice.ShouldBeNull();
        filter.HasPrice.ShouldBeNull();
        filter.MinCountries.ShouldBeNull();
        filter.Sort.ShouldBe("-completeness");
        filter.Page.ShouldBe(1);
        filter.PageSize.ShouldBe(50);
    }

    [Fact]
    public void Parse_WhitespaceOnlyParameters_AreTreatedAsMissing()
    {
        var filter = ParseOk(new ListProvidersRequest(" ", " ", " ", " ", " ", " ", " ", " ", " ", " ", " ", " "));

        filter.Text.ShouldBeNull();
        filter.Countries.ShouldBeEmpty();
        filter.Sort.ShouldBe("-completeness");
        filter.Page.ShouldBe(1);
        filter.PageSize.ShouldBe(50);
    }

    // ---- q ----

    [Fact]
    public void Parse_Text_TrimsLowersAndCollapsesWhitespace()
    {
        var filter = ParseOk(Empty with { Q = "  Remote \t  PEOPLE  " });

        filter.Text.ShouldBe("remote people");
    }

    [Fact]
    public void Parse_TextOf100Chars_IsAccepted() =>
        ParseOk(Empty with { Q = new string('a', 100) }).Text!.Length.ShouldBe(100);

    [Fact]
    public void Parse_TextLongerThan100Chars_ReturnsErrorUnderQ() =>
        ParseErrors(Empty with { Q = new string('a', 101) }).Keys.ShouldBe(["q"]);

    [Fact]
    public void Parse_TextLongOnlyBeforeCollapsing_IsAccepted() =>
        ParseOk(Empty with { Q = "a" + new string(' ', 150) + "b" }).Text.ShouldBe("a b");

    // ---- country ----

    [Fact]
    public void Parse_Countries_UpperCasesDropsBlanksAndDuplicates()
    {
        var filter = ParseOk(Empty with { Country = "us, de,,US , ,gb" });

        filter.Countries.ShouldBe(["US", "DE", "GB"]);
    }

    [Theory]
    [InlineData("USA")]
    [InlineData("U")]
    [InlineData("1A")]
    [InlineData("US,D3")]
    [InlineData("é1")]
    public void Parse_InvalidCountry_ReturnsErrorUnderCountry(string country) =>
        ParseErrors(Empty with { Country = country }).Keys.ShouldBe(["country"]);

    [Fact]
    public void Parse_TenCountries_IsAccepted() =>
        ParseOk(Empty with { Country = "AA,BB,CC,DD,EE,FF,GG,HH,II,JJ" }).Countries.Count.ShouldBe(10);

    [Fact]
    public void Parse_ElevenCountries_ReturnsErrorUnderCountry() =>
        ParseErrors(Empty with { Country = "AA,BB,CC,DD,EE,FF,GG,HH,II,JJ,KK" }).Keys.ShouldBe(["country"]);

    [Fact]
    public void Parse_ElevenCodesWithDuplicates_CountsDistinctCodes() =>
        ParseOk(Empty with { Country = "AA,BB,CC,DD,EE,FF,GG,HH,II,JJ,aa" }).Countries.Count.ShouldBe(10);

    // ---- ownedEntity ----

    [Theory]
    [InlineData("true", true)]
    [InlineData("TRUE", true)]
    [InlineData("false", false)]
    public void Parse_OwnedEntityWithCountry_IsAccepted(string value, bool expected) =>
        ParseOk(Empty with { Country = "US", OwnedEntity = value }).OwnedEntity.ShouldBe(expected);

    [Fact]
    public void Parse_OwnedEntityWithoutCountry_ReturnsErrorUnderOwnedEntity() =>
        ParseErrors(Empty with { OwnedEntity = "true" }).Keys.ShouldBe(["ownedEntity"]);

    [Fact]
    public void Parse_OwnedEntityWithInvalidCountry_ReportsOnlyCountry() =>
        ParseErrors(Empty with { Country = "USA", OwnedEntity = "true" }).Keys.ShouldBe(["country"]);

    [Theory]
    [InlineData("yes")]
    [InlineData("1")]
    public void Parse_OwnedEntityNotBool_ReturnsErrorUnderOwnedEntity(string value) =>
        ParseErrors(Empty with { Country = "US", OwnedEntity = value }).Keys.ShouldBe(["ownedEntity"]);

    // ---- service ----

    [Fact]
    public void Parse_Services_CombinesFlagsCaseInsensitively()
    {
        var filter = ParseOk(Empty with { Service = "employer-of-record, GLOBALPAYROLL,,employer-of-record" });

        filter.Services.ShouldBe(["employer-of-record", "global-payroll"]);
    }

    [Theory]
    [InlineData("None")]
    [InlineData("none")]
    [InlineData("1")]
    [InlineData("3")]
    [InlineData("Eor,Payroll")]
    [InlineData("Eor|Peo")]
    public void Parse_InvalidService_ReturnsErrorUnderService(string service) =>
        ParseErrors(Empty with { Service = service }).Keys.ShouldBe(["service"]);

    [Fact]
    public void Parse_InvalidService_ListsAllowedSlugs()
    {
        var message = ParseErrors(Empty with { Service = "x" })["service"].ShouldHaveSingleItem();

        message.ShouldBe("Use one or more of: " + string.Join(", ", ServiceSeed.Slugs) + ".");
    }

    [Fact]
    public void Parse_ServiceSlugs_ReturnsSlugsInInputOrder()
    {
        var filter = ParseOk(Empty with { Service = "peo,employer-of-record" });

        filter.Services.ShouldBe(["peo", "employer-of-record"]);
    }

    [Fact]
    public void Parse_RepeatedServiceKeysJoinedWithCommas_ReturnsEverySlug()
    {
        // ASP.NET Core binds service=employer-of-record&service=global-payroll to a string as "employer-of-record,global-payroll".
        var filter = ParseOk(Empty with { Service = "employer-of-record,global-payroll" });

        filter.Services.ShouldBe(["employer-of-record", "global-payroll"]);
    }

    [Theory]
    [InlineData("Eor", "employer-of-record")]
    [InlineData("eor", "employer-of-record")]
    [InlineData("EOR", "employer-of-record")]
    [InlineData("ContractorOfRecord", "contractor-of-record")]
    [InlineData("ContractorManagement", "contractor-management")]
    [InlineData("GlobalPayroll", "global-payroll")]
    [InlineData("Peo", "peo")]
    [InlineData("VisaSponsorship", "visa-immigration")]
    [InlineData("visasponsorship", "visa-immigration")]
    public void Parse_LegacyServiceName_ReturnsSlug(string service, string expected) =>
        ParseOk(Empty with { Service = service }).Services.ShouldBe([expected]);

    [Theory]
    [InlineData("Employer-Of-Record")]
    [InlineData("Global-Payroll")]
    [InlineData(" HRIS ")]
    public void Parse_SlugInAnyCase_ReturnsLowerCaseSlug(string service) =>
        ParseOk(Empty with { Service = service }).Services.ShouldHaveSingleItem().ShouldBe(service.Trim().ToLowerInvariant());

    [Fact]
    public void Parse_SlugAndItsLegacyName_ReturnsOneSlug()
    {
        var filter = ParseOk(Empty with { Service = "visa-immigration,VisaSponsorship,VISA-IMMIGRATION" });

        filter.Services.ShouldBe(["visa-immigration"]);
    }

    [Fact]
    public void Parse_OneUnknownAmongValidServices_ReturnsErrorUnderService() =>
        ParseErrors(Empty with { Service = "employer-of-record,payroll" }).Keys.ShouldBe(["service"]);

    [Fact]
    public void Parse_BlankService_ReturnsNoServiceFilter() =>
        ParseOk(Empty with { Service = " , " }).Services.ShouldBeEmpty();

    // ---- entityModel ----

    [Fact]
    public void Parse_EntityModels_DedupesCaseInsensitively()
    {
        var filter = ParseOk(Empty with { EntityModel = "partner, HYBRID ,Partner" });

        filter.EntityModels.ShouldBe([EntityModel.Partner, EntityModel.Hybrid]);
    }

    [Fact]
    public void Parse_EntityModelUnknownName_IsAccepted() =>
        ParseOk(Empty with { EntityModel = "unknown" }).EntityModels.ShouldBe([EntityModel.Unknown]);

    [Theory]
    [InlineData("0")]
    [InlineData("2")]
    [InlineData("-1")]
    [InlineData("Owned")]
    public void Parse_InvalidEntityModel_ReturnsErrorUnderEntityModel(string model) =>
        ParseErrors(Empty with { EntityModel = model }).Keys.ShouldBe(["entityModel"]);

    // ---- prices / numbers ----

    [Fact]
    public void Parse_PriceRange_IsAccepted()
    {
        var filter = ParseOk(Empty with { MinPrice = " 100 ", MaxPrice = "100" });

        (filter.MinPrice, filter.MaxPrice).ShouldBe((100, 100));
    }

    [Fact]
    public void Parse_MinPriceAboveMaxPrice_ReturnsErrorUnderMinPrice() =>
        ParseErrors(Empty with { MinPrice = "500", MaxPrice = "100" }).Keys.ShouldBe(["minPrice"]);

    [Theory]
    [InlineData("-1")]
    [InlineData("+5")]
    [InlineData("1.5")]
    [InlineData("1e3")]
    [InlineData("abc")]
    [InlineData("99999999999")]
    public void Parse_InvalidMinPrice_ReturnsErrorUnderMinPrice(string value) =>
        ParseErrors(Empty with { MinPrice = value }).Keys.ShouldBe(["minPrice"]);

    [Fact]
    public void Parse_InvalidMaxPrice_ReturnsErrorUnderMaxPrice() =>
        ParseErrors(Empty with { MaxPrice = "-1" }).Keys.ShouldBe(["maxPrice"]);

    [Theory]
    [InlineData("true", true)]
    [InlineData("False", false)]
    public void Parse_HasPrice_IsParsed(string value, bool expected) =>
        ParseOk(Empty with { HasPrice = value }).HasPrice.ShouldBe(expected);

    [Fact]
    public void Parse_InvalidHasPrice_ReturnsErrorUnderHasPrice() =>
        ParseErrors(Empty with { HasPrice = "maybe" }).Keys.ShouldBe(["hasPrice"]);

    [Fact]
    public void Parse_MinCountriesZero_IsAccepted() =>
        ParseOk(Empty with { MinCountries = "0" }).MinCountries.ShouldBe(0);

    [Fact]
    public void Parse_NegativeMinCountries_ReturnsErrorUnderMinCountries() =>
        ParseErrors(Empty with { MinCountries = "-5" }).Keys.ShouldBe(["minCountries"]);

    // ---- sort ----

    [Theory]
    [InlineData("name", "name")]
    [InlineData(" -PRICE ", "-price")]
    [InlineData("-countries", "-countries")]
    [InlineData("Founded", "founded")]
    [InlineData("-Completeness", "-completeness")]
    [InlineData("completeness", "completeness")]
    public void Parse_KnownSort_IsNormalized(string sort, string expected) =>
        ParseOk(Empty with { Sort = sort }).Sort.ShouldBe(expected);

    [Theory]
    [InlineData("updated")]
    [InlineData("-updated")]
    [InlineData("bogus")]
    [InlineData("sources")]
    [InlineData("-sources")]
    public void Parse_UnknownSort_ReturnsErrorUnderSort(string sort) =>
        ParseErrors(Empty with { Sort = sort }).Keys.ShouldBe(["sort"]);

    [Fact]
    public void Parse_UnknownSort_ListsAllowedKeys()
    {
        var message = ParseErrors(Empty with { Sort = "updated" })["sort"].ShouldHaveSingleItem();

        message.ShouldContain("name, price, countries, founded, completeness");
    }

    // ---- paging ----

    [Fact]
    public void Parse_PageAndPageSize_AreParsed()
    {
        var filter = ParseOk(Empty with { Page = "3", PageSize = "200" });

        (filter.Page, filter.PageSize).ShouldBe((3, 200));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("x")]
    public void Parse_InvalidPage_ReturnsErrorUnderPage(string page) =>
        ParseErrors(Empty with { Page = page }).Keys.ShouldBe(["page"]);

    [Theory]
    [InlineData("0")]
    [InlineData("201")]
    [InlineData("x")]
    public void Parse_InvalidPageSize_ReturnsErrorUnderPageSize(string pageSize) =>
        ParseErrors(Empty with { PageSize = pageSize }).Keys.ShouldBe(["pageSize"]);

    // ---- several errors ----

    [Fact]
    public void Parse_SeveralInvalidParameters_ReturnsOneErrorPerParameter()
    {
        var errors = ParseErrors(Empty with { Country = "USA", Service = "None", Sort = "updated", PageSize = "0" });

        errors.Keys.ShouldBe(["country", "service", "sort", "pageSize"], ignoreOrder: true);
    }
}
