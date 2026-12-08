using EorProvider.Api.Features.Import.UpsertSourceItem;

namespace EorProvider.UnitTests.Features.Import;

public sealed class UpsertSourceItemValidatorTests
{
    private static PriceRequest Price(string? service = "Eor", string? countryCode = null, string? plan = null, string? status = "Published") =>
        new(service, plan, countryCode, status, 59900, "usd", 59900, null, null, true, null, null, null);

    private static ProviderRequest Provider(
        string? name = "Deel",
        IReadOnlyList<string>? services = null,
        string? headquartersCountry = null,
        IReadOnlyList<PriceRequest>? prices = null,
        IReadOnlyList<TermRequest>? terms = null,
        IReadOnlyList<CountryRequest>? countries = null,
        IReadOnlyList<RatingRequest>? ratings = null) =>
        new(name, null, null, null, headquartersCountry, null, services, null, null, prices, terms, countries, ratings);

    private static UpsertSourceItemRequest Request(ProviderRequest? provider = null, string? url = "https://besteor.example/deel", string? type = "ProviderProfile") =>
        new(new SourceRequest("besteor", "Best EOR", "https://besteor.example", "Html", null), url, null, type, provider ?? Provider());

    [Fact]
    public void Validate_ValidRequest_ReturnsNormalizedWithoutErrors()
    {
        var (normalized, errors) = UpsertSourceItemValidator.Validate(Request());

        errors.ShouldBeEmpty();
        normalized.ShouldNotBeNull();
    }

    [Fact]
    public void Validate_NullBody_ReturnsBodyError()
    {
        var (normalized, errors) = UpsertSourceItemValidator.Validate(null);

        normalized.ShouldBeNull();
        errors.Keys.ShouldBe(["body"]);
    }

    [Fact]
    public void Validate_MissingUrlAndName_ReturnsErrorPerField()
    {
        var (normalized, errors) = UpsertSourceItemValidator.Validate(Request(Provider(name: "  "), url: null));

        normalized.ShouldBeNull();
        errors.Keys.ShouldBe(["url", "provider.name"], ignoreOrder: true);
    }

    [Fact]
    public void Validate_InvalidFieldInSecondListItem_UsesIndexedErrorKey()
    {
        var request = Request(Provider(prices: [Price(), Price(service: "Bogus", countryCode: "DE")]));

        var (_, errors) = UpsertSourceItemValidator.Validate(request);

        errors.Keys.ShouldBe(["provider.prices[1].service"]);
    }

    [Fact]
    public void Validate_DuplicateNaturalKey_ReturnsErrorOnLaterItem()
    {
        var request = Request(Provider(prices: [Price(countryCode: "DE"), Price(service: "eor", countryCode: "de")]));

        var (normalized, errors) = UpsertSourceItemValidator.Validate(request);

        normalized.ShouldBeNull();
        errors.Keys.ShouldBe(["provider.prices[1]"]);
    }

    [Fact]
    public void Validate_DuplicateTermKind_ReturnsError()
    {
        var request = Request(Provider(terms:
        [
            new TermRequest("Deposit", "Charged", null, null, null),
            new TermRequest("deposit", "None", null, null, null),
        ]));

        var (_, errors) = UpsertSourceItemValidator.Validate(request);

        errors.Keys.ShouldBe(["provider.terms[1]"]);
    }

    [Fact]
    public void Validate_LowerCaseCodes_ReturnsUpperCaseCodes()
    {
        var request = Request(Provider(
            headquartersCountry: "us",
            prices: [Price(countryCode: "de")],
            countries: [new CountryRequest(" gb ", null, null, null, null)]));

        var (normalized, _) = UpsertSourceItemValidator.Validate(request);

        var provider = normalized.ShouldNotBeNull().Provider.ShouldNotBeNull();
        provider.HeadquartersCountry.ShouldBe("US");
        provider.Prices.ShouldNotBeNull()[0].CountryCode.ShouldBe("DE");
        provider.Prices[0].Currency.ShouldBe("USD");
        provider.Countries.ShouldNotBeNull()[0].CountryCode.ShouldBe("GB");
    }

    [Fact]
    public void Validate_EnumNamesInAnyCase_ReturnsCanonicalNames()
    {
        var request = Request(
            Provider(services: ["eor", "PEO", "Eor"], prices: [Price(service: "eOr", status: "published")]),
            type: "providerprofile");

        var (normalized, _) = UpsertSourceItemValidator.Validate(request);

        normalized.ShouldNotBeNull();
        normalized.Type.ShouldBe("ProviderProfile");
        var provider = normalized.Provider.ShouldNotBeNull();
        provider.Services.ShouldBe(["Eor", "Peo"]);
        provider.Prices.ShouldNotBeNull()[0].Service.ShouldBe("Eor");
        provider.Prices[0].Status.ShouldBe("Published");
        provider.Prices[0].Period.ShouldBe("PerEmployeeMonth");
        provider.Prices[0].Billing.ShouldBe("Unknown");
    }

    [Theory]
    [InlineData("1")]
    [InlineData("Eor,Peo")]
    [InlineData("Eor, Peo")]
    [InlineData("Unknown")]
    public void Validate_ServiceNumberCombinationOrUndefined_ReturnsError(string service)
    {
        var (normalized, errors) = UpsertSourceItemValidator.Validate(Request(Provider(services: [service])));

        normalized.ShouldBeNull();
        errors.Keys.ShouldBe(["provider.services[0]"]);
    }

    [Theory]
    [InlineData("None")]
    [InlineData("none")]
    public void Validate_NoneService_ReturnsErrorAtItsIndex(string service)
    {
        var (normalized, errors) = UpsertSourceItemValidator.Validate(Request(Provider(services: ["Eor", service])));

        normalized.ShouldBeNull();
        errors.Keys.ShouldBe(["provider.services[1]"]);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("99")]
    [InlineData("Profile")]
    public void Validate_InvalidItemType_ReturnsTypeError(string type)
    {
        var (_, errors) = UpsertSourceItemValidator.Validate(Request(type: type));

        errors.Keys.ShouldBe(["type"]);
    }

    [Theory]
    [InlineData("deu")]
    [InlineData("d1")]
    public void Validate_InvalidCountryCode_ReturnsError(string code)
    {
        var (_, errors) = UpsertSourceItemValidator.Validate(Request(Provider(countries: [new CountryRequest(code, null, null, null, null)])));

        errors.Keys.ShouldBe(["provider.countries[0].countryCode"]);
    }

    [Theory]
    [InlineData("ftp://besteor.example/deel")]
    [InlineData("besteor.example/deel")]
    public void Validate_NonHttpUrl_ReturnsUrlError(string url)
    {
        var (_, errors) = UpsertSourceItemValidator.Validate(Request(url: url));

        errors.Keys.ShouldBe(["url"]);
    }

    [Fact]
    public void Validate_RatingScoreAboveScale_ReturnsScoreError()
    {
        var (_, errors) = UpsertSourceItemValidator.Validate(
            Request(Provider(ratings: [new RatingRequest("G2", 6m, 5m, 10, null, null)])));

        errors.Keys.ShouldBe(["provider.ratings[0].score"]);
    }
}
