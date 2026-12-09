using EorProvider.Api.Features.Import.UpsertSourceItem;
using EorProvider.Api.Infrastructure.Database;

namespace EorProvider.UnitTests.Features.Import;

public sealed class CountryResolverTests
{
    private static readonly CountryResolver Seeded = new(CountrySeed.All.Select(r => (r.Code, r.Alpha3, r.Name)));

    // ---- codes ----

    [Theory]
    [InlineData("DE")]
    [InlineData("de")]
    [InlineData("dE")]
    [InlineData("  de ")]
    public void Resolve_Alpha2InAnyCase_ReturnsUpperCaseCode(string value) =>
        Seeded.Resolve(value).ShouldBe("DE");

    [Theory]
    [InlineData("DEU")]
    [InlineData("deu")]
    [InlineData(" Deu ")]
    public void Resolve_Alpha3InAnyCase_ReturnsAlpha2(string value) =>
        Seeded.Resolve(value).ShouldBe("DE");

    [Fact]
    public void Resolve_Kosovo_ReturnsXk()
    {
        Seeded.Resolve("XK").ShouldBe("XK");
        Seeded.Resolve("XKX").ShouldBe("XK");
        Seeded.Resolve("Kosovo").ShouldBe("XK");
    }

    // ---- names ----

    [Theory]
    [InlineData("Germany", "DE")]
    [InlineData("GERMANY", "DE")]
    [InlineData("  united   states ", "US")]
    [InlineData("United Kingdom", "GB")]
    public void Resolve_EnglishNameInAnyCaseAndSpacing_ReturnsCode(string value, string code) =>
        Seeded.Resolve(value).ShouldBe(code);

    [Theory]
    [InlineData("Côte d’Ivoire", "CI")]
    [InlineData("Côte d'Ivoire", "CI")]
    [InlineData("Cote d'Ivoire", "CI")]
    [InlineData("Cote dIvoire", "CI")]
    [InlineData("Aland Islands", "AX")]
    [InlineData("Åland Islands", "AX")]
    [InlineData("Turkiye", "TR")]
    [InlineData("Türkiye", "TR")]
    public void Resolve_DiacriticsAndCurlyApostrophes_AreIgnored(string value, string code) =>
        Seeded.Resolve(value).ShouldBe(code);

    [Theory]
    [InlineData("Bosnia & Herzegovina")]
    [InlineData("Bosnia and Herzegovina")]
    [InlineData("bosnia-and-herzegovina")]
    public void Resolve_AmpersandOrAnd_MatchesSameCountry(string value) =>
        Seeded.Resolve(value).ShouldBe("BA");

    [Theory]
    [InlineData("St. Kitts & Nevis")]
    [InlineData("St Kitts and Nevis")]
    [InlineData("Saint Kitts and Nevis")]
    [InlineData("saint kitts & nevis")]
    public void Resolve_StDotStOrSaint_MatchesSameCountry(string value) =>
        Seeded.Resolve(value).ShouldBe("KN");

    [Fact]
    public void Resolve_SaintSpelledOutForSeededStName_ReturnsCode() =>
        Seeded.Resolve("Saint Helena").ShouldBe("SH"); // seeded as "St. Helena"; no alias for this spelling

    [Theory]
    [InlineData("The Gambia", "GM")]
    [InlineData("the Bahamas", "BS")]
    [InlineData("The United States", "US")]
    public void Resolve_LeadingThe_IsIgnored(string value, string code) =>
        Seeded.Resolve(value).ShouldBe(code);

    // ---- aliases ----

    [Theory]
    [InlineData("UK", "GB")]
    [InlineData("u.k.", "GB")]
    [InlineData("Great Britain", "GB")]
    [InlineData("UAE", "AE")]
    [InlineData("USA", "US")]
    [InlineData("U.S.", "US")]
    [InlineData("u.s.a.", "US")]
    [InlineData("United States of America", "US")]
    [InlineData("Korea, Republic of", "KR")]
    [InlineData("Czech Republic", "CZ")]
    [InlineData("Ivory Coast", "CI")]
    public void Resolve_Alias_ReturnsCode(string value, string code) =>
        Seeded.Resolve(value).ShouldBe(code);

    [Fact]
    public void Resolve_AliasWhoseCodeIsNotInRows_ReturnsNull()
    {
        var resolver = new CountryResolver([("DE", "DEU", "Germany")]);

        resolver.Resolve("UK").ShouldBeNull();
        resolver.Resolve("Germany").ShouldBe("DE");
    }

    [Fact]
    public void Resolve_SeededNameClashingWithAlias_SeededNameWins()
    {
        // "Congo" is an alias for CG; a row named "Congo" with another code takes the name.
        var resolver = new CountryResolver([("CD", "COD", "Congo"), ("CG", "COG", "Congo - Brazzaville")]);

        resolver.Resolve("Congo").ShouldBe("CD");
    }

    // ---- unknown ----

    [Theory]
    [InlineData("Atlantis")]
    [InlineData("ZZ")]
    [InlineData("ZZZ")]
    [InlineData("D1")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Germany Republic")]
    public void Resolve_Unknown_ReturnsNull(string value) =>
        Seeded.Resolve(value).ShouldBeNull();

    [Fact]
    public void Resolve_Null_Throws() =>
        Should.Throw<ArgumentNullException>(() => Seeded.Resolve(null!));

    [Fact]
    public void Ctor_NullRows_Throws() =>
        Should.Throw<ArgumentNullException>(() => new CountryResolver(null!));

    // ---- Normalize ----

    [Theory]
    [InlineData("  St. Kitts & Nevis ", "saint kitts and nevis")]
    [InlineData("Côte d’Ivoire", "cote divoire")]
    [InlineData("U.S.A.", "usa")]
    [InlineData("Korea, Republic of", "korea republic of")]
    [InlineData("Guinea-Bissau", "guinea bissau")]
    [InlineData("Falkland Islands (Malvinas)", "falkland islands malvinas")]
    [InlineData("The Gambia", "gambia")]
    [InlineData("The", "the")]
    [InlineData("Ålanď", "aland")]
    [InlineData("", "")]
    public void Normalize_Value_ReturnsMatchKey(string value, string expected) =>
        CountryResolver.Normalize(value).ShouldBe(expected);
}
