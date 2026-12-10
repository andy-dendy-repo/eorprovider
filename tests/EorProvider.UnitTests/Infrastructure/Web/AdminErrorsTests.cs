using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Web;

namespace EorProvider.UnitTests.Infrastructure.Web;

public sealed class AdminErrorsTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Text_EmptyOptional_ReturnsNullWithoutError(string? value)
    {
        var errors = new AdminErrors();

        errors.Text(value, "plan", 10).ShouldBeNull();
        errors.Any.ShouldBeFalse();
    }

    [Fact]
    public void Text_EmptyRequired_AddsCustomMessage()
    {
        var errors = new AdminErrors();

        errors.Text(" ", "name", 10, required: true, "Enter the name.");

        errors.Result["name"].ShouldBe(["Enter the name."]);
    }

    [Fact]
    public void Text_Padded_ReturnsTrimmed() => new AdminErrors().Text("  Core  ", "plan", 4).ShouldBe("Core");

    [Fact]
    public void Text_TooLongAfterTrim_AddsLengthError()
    {
        var errors = new AdminErrors();

        errors.Text(" abcde ", "plan", 4);

        errors.Result["plan"].ShouldBe(["At most 4 characters."]);
    }

    [Theory]
    [InlineData("https://acme.example")]
    [InlineData("http://acme.example/pricing")]
    public void Url_Http_NoError(string value)
    {
        var errors = new AdminErrors();

        errors.Url(value, "sourceUrl", 200).ShouldBe(value);
        errors.Any.ShouldBeFalse();
    }

    [Theory]
    [InlineData("ftp://acme.example")]
    [InlineData("javascript:alert(1)")]
    [InlineData("acme.example")]
    [InlineData("/pricing")]
    public void Url_NotAbsoluteHttp_AddsError(string value)
    {
        var errors = new AdminErrors();

        errors.Url(value, "sourceUrl", 200);

        errors.Result["sourceUrl"].ShouldBe(["Enter an absolute http:// or https:// URL."]);
    }

    [Theory]
    [InlineData("usd", "USD")]
    [InlineData(" Eur ", "EUR")]
    public void Currency_ThreeLetters_ReturnsUpperCase(string value, string expected)
    {
        var errors = new AdminErrors();

        errors.Currency(value, "currency").ShouldBe(expected);
        errors.Any.ShouldBeFalse();
    }

    [Theory]
    [InlineData("US")]
    [InlineData("U5D")]
    [InlineData("DOLLAR")]
    [InlineData("ÉUR")]
    public void Currency_NotThreeAsciiLetters_AddsError(string value)
    {
        var errors = new AdminErrors();

        errors.Currency(value, "currency");

        errors.Result["currency"].ShouldContain("Must be 3 letters (ISO 4217), e.g. USD.");
    }

    [Theory]
    [InlineData("partner", EntityModel.Partner)]
    [InlineData(" OWNEDENTITIES ", EntityModel.OwnedEntities)]
    public void EnumValue_NameAnyCase_Parses(string value, EntityModel expected)
    {
        var errors = new AdminErrors();

        errors.EnumValue<EntityModel>(value, "entityModel").ShouldBe(expected);
        errors.Any.ShouldBeFalse();
    }

    [Theory]
    [InlineData("2")]
    [InlineData("-1")]
    [InlineData("Partner,Hybrid")]
    [InlineData("Big")]
    public void EnumValue_NumberCombinationOrUnknown_AddsErrorListingNames(string value)
    {
        var errors = new AdminErrors();

        errors.EnumValue<EntityModel>(value, "entityModel").ShouldBeNull();
        errors.Result["entityModel"].ShouldBe(["Use one of: Unknown, OwnedEntities, Partner, Hybrid, Aggregator."]);
    }

    [Fact]
    public void EnumValue_RequiredEmpty_AddsRequired()
    {
        var errors = new AdminErrors();

        errors.EnumValue<TermStatus>("", "status").ShouldBeNull();
        errors.Result["status"].ShouldBe(["Required."]);
    }

    [Fact]
    public void EnumValue_OptionalEmpty_ReturnsFallback()
    {
        var errors = new AdminErrors();

        errors.EnumValue(null, "billing", BillingCycle.Monthly).ShouldBe(BillingCycle.Monthly);
        errors.Any.ShouldBeFalse();
    }

    [Fact]
    public void EnumValue_OptionalInvalid_ReturnsFallbackAndAddsError()
    {
        var errors = new AdminErrors();

        errors.EnumValue("Weekly", "billing", BillingCycle.Unknown).ShouldBe(BillingCycle.Unknown);
        errors.Any.ShouldBeTrue();
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0L)]
    [InlineData(300L)]
    public void Range_InsideOrNull_NoError(long? value)
    {
        var errors = new AdminErrors();

        errors.Range(value, "countriesCovered", 0, 300);

        errors.Any.ShouldBeFalse();
    }

    [Theory]
    [InlineData(-1L)]
    [InlineData(301L)]
    public void Range_Outside_AddsError(long value)
    {
        var errors = new AdminErrors();

        errors.Range(value, "countriesCovered", 0, 300);

        errors.Result["countriesCovered"].ShouldBe(["Must be between 0 and 300."]);
    }

    [Fact]
    public void Add_SameFieldTwice_KeepsBothMessagesInOrder()
    {
        var errors = new AdminErrors();

        errors.Add("slug", "first");
        errors.Add("slug", "second");

        errors.Result["slug"].ShouldBe(["first", "second"]);
    }

    [Theory]
    [InlineData("Deposit", true)]
    [InlineData("deposit", true)]
    [InlineData("1", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    [InlineData("Deposit,FxMarkup", false)]
    public void TryParseEnum_FollowsImportRule(string? value, bool expected) =>
        AdminErrors.TryParseEnum<TermKind>(value, out _).ShouldBe(expected);
}
