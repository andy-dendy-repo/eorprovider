using EorProvider.Api.Infrastructure.Database;

namespace EorProvider.UnitTests.Infrastructure.Database;

public sealed class ServiceSeedTests
{
    [Fact]
    public void All_Has12Rows() =>
        ServiceSeed.All.Count.ShouldBe(12);

    [Fact]
    public void All_IdsSlugsAndSortOrdersAreUnique()
    {
        ServiceSeed.All.Select(r => r.Id).ShouldBeUnique();
        ServiceSeed.All.Select(r => r.Slug).ShouldBeUnique();
        ServiceSeed.All.Select(r => r.SortOrder).ShouldBeUnique();
    }

    [Fact]
    public void All_SlugsAreLowerCaseKebab() =>
        ServiceSeed.All.ShouldAllBe(r => r.Slug.Length > 0 && r.Slug.All(c => char.IsAsciiLetterLower(c) || c == '-'));

    [Fact]
    public void All_FieldsFitColumnLengths() =>
        ServiceSeed.All.ShouldAllBe(r => r.Slug.Length <= FieldLengths.Slug && r.Name.Length > 0 && r.Name.Length <= FieldLengths.Name);

    [Fact]
    public void All_LegacyFlagServicesKeepTheirIds()
    {
        // Ids 1-6 are referenced by the MigrateProviderServices SQL through their slugs; renumbering them breaks existing rows.
        ServiceSeed.All.Take(6).Select(r => (r.Id, r.Slug)).ShouldBe(
        [
            (1, "employer-of-record"), (2, "contractor-of-record"), (3, "contractor-management"), (4, "global-payroll"), (5, "peo"), (6, "visa-immigration"),
        ]);
    }

    [Fact]
    public void Slugs_Always_FollowSortOrder() =>
        ServiceSeed.Slugs.ShouldBe(ServiceSeed.All.OrderBy(r => r.SortOrder).Select(r => r.Slug));

    [Fact]
    public void LegacyAliases_Always_PointToSeededSlugs() =>
        ServiceSeed.LegacyAliases.Values.ShouldAllBe(slug => ServiceSeed.Slugs.Contains(slug));

    [Theory]
    [InlineData("employer-of-record", "employer-of-record")]
    [InlineData("global-payroll", "global-payroll")]
    [InlineData("GLOBAL-PAYROLL", "global-payroll")]
    [InlineData("  hris  ", "hris")]
    [InlineData("compliance", "compliance")]
    public void Resolve_Slug_ReturnsSeededSlug(string value, string expected) =>
        ServiceSeed.Resolve(value).ShouldBe(expected);

    [Theory]
    [InlineData("Eor", "employer-of-record")]
    [InlineData("eor", "employer-of-record")]
    [InlineData(" EOR ", "employer-of-record")]
    [InlineData("ContractorOfRecord", "contractor-of-record")]
    [InlineData("ContractorManagement", "contractor-management")]
    [InlineData("GlobalPayroll", "global-payroll")]
    [InlineData("globalpayroll", "global-payroll")]
    [InlineData("Peo", "peo")]
    [InlineData("VisaSponsorship", "visa-immigration")]
    public void Resolve_LegacyName_ReturnsSlug(string value, string expected) =>
        ServiceSeed.Resolve(value).ShouldBe(expected);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("None")]
    [InlineData("1")]
    [InlineData("payroll")]
    [InlineData("global payroll")]
    [InlineData("employer-of-record,peo")]
    public void Resolve_UnknownOrBlank_ReturnsNull(string? value) =>
        ServiceSeed.Resolve(value).ShouldBeNull();

    [Theory]
    [InlineData("employer-of-record", 1)]
    [InlineData("visa-immigration", 6)]
    [InlineData("compliance", 12)]
    [InlineData("GlobalPayroll", 4)]
    [InlineData("VisaSponsorship", 6)]
    [InlineData("eor", 1)]
    public void Id_KnownSlugOrLegacyName_ReturnsSeededId(string value, int expected) =>
        ServiceSeed.Id(value).ShouldBe(expected);

    [Fact]
    public void Id_Unknown_Throws() =>
        Should.Throw<ArgumentException>(() => ServiceSeed.Id("payroll"));
}
