using EorProvider.Api.Features.Import.UpsertSourceItem;

namespace EorProvider.UnitTests.Features.Import;

public sealed class AliasNormalizerTests
{
    [Theory]
    [InlineData("Deel", "deel")]
    [InlineData("  Deel   Inc ", "deel inc")]
    [InlineData("Remote\t\nCom", "remote com")]
    [InlineData("Acme, Inc.", "acme, inc.")]
    [InlineData("", "")]
    public void Normalize_Value_ReturnsLowerCaseTrimmedCollapsed(string value, string expected) =>
        AliasNormalizer.Normalize(value).ShouldBe(expected);

    [Theory]
    [InlineData("Deel", "deel")]
    [InlineData("Rémote & Co.", "remote-co")]
    [InlineData("Oyster HR", "oyster-hr")]
    [InlineData("  --Acme,  Inc.--  ", "acme-inc")]
    [InlineData("Señor Pagos Ölçü", "senor-pagos-olcu")]
    [InlineData("G-P (Globalization Partners)", "g-p-globalization-partners")]
    [InlineData("Velocity Global 2", "velocity-global-2")]
    public void Slugify_Name_ReturnsAsciiLowerCaseDashedSlug(string value, string expected) =>
        AliasNormalizer.Slugify(value).ShouldBe(expected);

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("&!?")]
    [InlineData("株式会社")]
    public void Slugify_NoAsciiLettersOrDigits_ReturnsEmpty(string value) =>
        AliasNormalizer.Slugify(value).ShouldBe(string.Empty);
}
