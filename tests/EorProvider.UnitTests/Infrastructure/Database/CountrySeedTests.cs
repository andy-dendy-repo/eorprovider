using EorProvider.Api.Features.Import.UpsertSourceItem;
using EorProvider.Api.Infrastructure.Database;

namespace EorProvider.UnitTests.Infrastructure.Database;

public sealed class CountrySeedTests
{
    private static IReadOnlyList<CountrySeed.Row> Rows => CountrySeed.All;

    [Fact]
    public void All_Has250Rows() =>
        Rows.Count.ShouldBe(250);

    [Fact]
    public void All_CodesAreUniqueTwoUpperCaseLetters()
    {
        Rows.Select(r => r.Code).ShouldBeUnique();
        Rows.ShouldAllBe(r => r.Code.Length == 2 && r.Code.All(char.IsAsciiLetterUpper));
    }

    [Fact]
    public void All_Alpha3CodesAreUniqueThreeUpperCaseLetters()
    {
        Rows.Select(r => r.Alpha3).ShouldBeUnique();
        Rows.ShouldAllBe(r => r.Alpha3.Length == 3 && r.Alpha3.All(char.IsAsciiLetterUpper));
    }

    [Fact]
    public void All_SlugsAreUniqueLowerCaseKebab()
    {
        Rows.Select(r => r.Slug).ShouldBeUnique();
        Rows.ShouldAllBe(r => r.Slug.Length > 0 && r.Slug.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '-'));
    }

    [Fact]
    public void All_ContainsKosovo() =>
        Rows.ShouldContain(r => r.Code == "XK" && r.Alpha3 == "XKX" && r.Name == "Kosovo");

    [Fact]
    public void All_FieldsFitColumnLengths() =>
        Rows.ShouldAllBe(r => r.Name.Length > 0 && r.Name.Length <= FieldLengths.CountryName
            && r.Slug.Length <= FieldLengths.Slug
            && r.Region.Length > 0 && r.Region.Length <= FieldLengths.Region);

    [Fact]
    public void All_NamesAreUniqueAfterNormalization() =>
        Rows.Select(r => CountryResolver.Normalize(r.Name)).ShouldBeUnique();

    [Fact]
    public void CountryAliases_AllTargetSeededCodes() =>
        CountryAliases.All.Values.Except(Rows.Select(r => r.Code)).ShouldBeEmpty();

    [Fact]
    public void CountryAliases_NoAliasResolvesAsAnotherSeededCountry()
    {
        var resolver = new CountryResolver(Rows.Select(r => (r.Code, r.Alpha3, r.Name)));

        CountryAliases.All.Where(a => resolver.Resolve(a.Key) != a.Value).Select(a => a.Key).ShouldBeEmpty();
    }
}
