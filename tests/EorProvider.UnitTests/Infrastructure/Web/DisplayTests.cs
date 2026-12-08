using EorProvider.Api.Infrastructure.Database.Entities;
using EorProvider.Api.Infrastructure.Web;

namespace EorProvider.UnitTests.Infrastructure.Web;

public sealed class DisplayTests
{
    // ---- HttpUrl ----

    [Theory]
    [InlineData("https://deel.com/pricing")]
    [InlineData("http://example.com")]
    public void HttpUrl_AbsoluteHttp_ReturnsUrl(string url) =>
        Display.HttpUrl(url).ShouldBe(url);

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("JavaScript:alert(1)")]
    [InlineData("data:text/html,<script>alert(1)</script>")]
    [InlineData("ftp://example.com/file")]
    [InlineData("/relative/path")]
    [InlineData("example.com")]
    [InlineData("")]
    [InlineData(null)]
    public void HttpUrl_NotAbsoluteHttp_ReturnsNull(string? url) =>
        Display.HttpUrl(url).ShouldBeNull();

    // ---- Country ----

    [Theory]
    [InlineData("US", "United States")]
    [InlineData("de", "Germany")]
    public void Country_KnownCode_ReturnsEnglishName(string code, string name) =>
        Display.Country(code).ShouldBe(name);

    [Theory]
    [InlineData("USA")]
    [InlineData("1A")]
    [InlineData("")]
    public void Country_NotTwoLetters_ReturnsInputAsIs(string code) =>
        Display.Country(code).ShouldBe(code);

    [Fact]
    public void Country_UnknownTwoLetterCode_ReturnsUpperCaseCode() =>
        Display.Country("zz").ShouldBe("ZZ");

    // ---- labels ----

    [Theory]
    [InlineData("OwnedEntities", "Owned entities")]
    [InlineData("Partner", "Partner network")]
    [InlineData("Unknown", null)]
    [InlineData("Bogus", null)]
    [InlineData(null, null)]
    public void EntityModelLabel_Name_ReturnsLabelOrNull(string? name, string? label) =>
        Display.EntityModelLabel(name).ShouldBe(label);

    [Fact]
    public void EntityModelLabel_UnknownEnum_ReturnsNull() =>
        Display.EntityModelLabel(EntityModel.Unknown).ShouldBeNull();

    [Theory]
    [InlineData("Eor", "EOR")]
    [InlineData("Peo", "PEO")]
    [InlineData("GlobalPayroll", "Global payroll")]
    [InlineData("SomethingNew", "SomethingNew")]
    public void ServiceLabel_Name_ReturnsLabel(string name, string label) =>
        Display.ServiceLabel(name).ShouldBe(label);

    // ---- numbers and dates ----

    [Theory]
    [InlineData(0, "$0")]
    [InlineData(599, "$599")]
    [InlineData(1200, "$1,200")]
    public void Usd_Amount_FormatsWithThousandsSeparator(int amount, string text) =>
        Display.Usd(amount).ShouldBe(text);

    [Fact]
    public void Date_Value_FormatsDayMonthYear() =>
        Display.Date(new DateOnly(2026, 12, 8)).ShouldBe("8 Dec 2026");

    [Fact]
    public void IsoDate_Value_FormatsYearMonthDay() =>
        Display.IsoDate(new DateOnly(2026, 1, 5)).ShouldBe("2026-01-05");

    [Fact]
    public void UtcDate_OffsetTimestamp_UsesUtcCalendarDate() =>
        Display.UtcDate(new DateTimeOffset(2026, 12, 9, 1, 0, 0, TimeSpan.FromHours(3))).ShouldBe(new DateOnly(2026, 12, 8));
}
