using EorProvider.Api.Features.Providers.ListProviders;

namespace EorProvider.UnitTests.Features.Providers;

/// <summary>Row monograms on the listing page: <see cref="ProvidersPageModel.Monogram"/> and <see cref="ProvidersPageModel.MonogramClass"/>.</summary>
public sealed class ProvidersPageMonogramTests
{
    private static readonly string[] SingleLetters = ["A", "B", "C", "D", "E", "F"];

    // ---- Monogram ----

    [Theory]
    [InlineData("Alpha EOR", "A")]
    [InlineData("deel", "D")]
    [InlineData("  remote.com", "R")]
    [InlineData("(3) Partners", "3")]
    [InlineData("9am Global", "9")]
    [InlineData("élan HR", "É")]
    public void Monogram_Name_IsFirstLetterOrDigitUppercased(string name, string expected) =>
        ProvidersPageModel.Monogram(name).ShouldBe(expected); // string ShouldBe is case-sensitive

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("&-!")]
    public void Monogram_NoLetterOrDigit_IsHash(string name) =>
        ProvidersPageModel.Monogram(name).ShouldBe("#");

    [Fact]
    public void Monogram_Null_Throws() =>
        Should.Throw<ArgumentNullException>(() => ProvidersPageModel.Monogram(null!));

    // ---- MonogramClass ----

    [Theory]
    [InlineData("")]
    [InlineData("Alpha EOR")]
    [InlineData("Beta EOR")]
    [InlineData("Legacy EOR")]
    [InlineData("élan HR")]
    [InlineData("A very long provider name that keeps going, Inc.")]
    public void MonogramClass_AnyName_IsOneOfSixTints(string name) =>
        ProvidersPageModel.MonogramClass(name).ShouldBeOneOf("mono-0", "mono-1", "mono-2", "mono-3", "mono-4", "mono-5");

    [Fact]
    public void MonogramClass_SameName_IsSameClass() =>
        ProvidersPageModel.MonogramClass("Alpha EOR").ShouldBe(ProvidersPageModel.MonogramClass(new string("Alpha EOR".ToCharArray())));

    [Fact]
    public void MonogramClass_KnownNames_AreStableAcrossProcesses()
    {
        // sum of UTF-16 code units mod 6: not string.GetHashCode, which is randomized per process
        ProvidersPageModel.MonogramClass("").ShouldBe("mono-0");
        ProvidersPageModel.MonogramClass("A").ShouldBe("mono-5"); // 65 % 6
        ProvidersPageModel.MonogramClass("AB").ShouldBe("mono-5"); // 131 % 6
    }

    [Fact]
    public void MonogramClass_SingleLetters_UseAllSixTints() =>
        SingleLetters.Select(ProvidersPageModel.MonogramClass).Distinct().Count().ShouldBe(6);

    [Fact]
    public void MonogramClass_Null_Throws() =>
        Should.Throw<ArgumentNullException>(() => ProvidersPageModel.MonogramClass(null!));
}
