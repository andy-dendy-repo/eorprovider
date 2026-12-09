using System.Text.RegularExpressions;
using ArchUnitNET.Fluent.Syntax.Elements.Types;
using ArchUnitNET.Fluent.Syntax.Elements.Types.Classes;
using ArchUnitNET.xUnitV3;
using static ArchUnitNET.Fluent.ArchRuleDefinition;
using static EorProvider.ArchTests.ArchFixture;

namespace EorProvider.ArchTests;

public sealed class VerticalSliceTests
{
    [Theory]
    [MemberData(nameof(ArchFixture.Slices), MemberType = typeof(ArchFixture))]
    public void Slice_DoesNotDependOnOtherSlices(string slice) =>
        Types().That().ResideInNamespaceMatching(NamespaceAndBelow(slice))
            .Should().NotDependOnAny(Types().That()
                .ResideInNamespaceMatching($"^{Escape(Features)}\\..*$")
                .And().DoNotResideInNamespaceMatching(NamespaceAndBelow(slice)))
            .Because("each slice is self-contained; share code via Infrastructure instead")
            .Check(Architecture);

    [Fact]
    public void Infrastructure_DoesNotDependOnFeatures() =>
        Types().That().ResideInNamespaceMatching(NamespaceAndBelow(Infrastructure))
            .Should().NotDependOnAny(Types().That().ResideInNamespaceMatching(NamespaceAndBelow(Features)))
            .Check(Architecture);

    /// <summary>
    /// Infrastructure types outside <c>Infrastructure.Database</c> that still use Domain entities. KNOWN EXCEPTION, reported when
    /// the rule was added (2026-12-09): <c>Web.SiteData</c> queries <c>db.Providers</c> and exposes
    /// <c>Expression&lt;Func&lt;Provider, bool&gt;&gt; Indexable</c>. Remove an entry once the type stops using entities;
    /// <see cref="InfrastructureExceptions_StillDependOnEntities"/> fails until then.
    /// </summary>
    private static readonly string[] EntityUsersOutsideDatabase = [$"{Infrastructure}.Web.SiteData"];

    [Fact]
    public void Infrastructure_OutsideDatabase_DoesNotDependOnDomainEntityClasses() =>
        InfrastructureOutsideDatabase()
            .Should().NotDependOnAny(EntityClasses())
            .Because("web helpers work on response records and Domain enums; only Database plumbing touches entities")
            .Check(Architecture);

    [Fact]
    public void Infrastructure_OutsideDatabase_DependsOnDomainEnums()
    {
        // Guard: the same subjects exist and do depend on Domain (enums, via Display), so the rule above sees real Domain dependencies.
        InfrastructureOutsideDatabase().GetObjects(Architecture).ShouldNotBeEmpty();
        InfrastructureOutsideDatabase()
            .Should().NotDependOnAny(Types().That().ResideInNamespaceMatching(NamespaceAndBelow(Domain)))
            .HasNoViolations(Architecture).ShouldBeFalse();
    }

    [Fact]
    public void EntityClasses_AreEntitiesWithoutEnums()
    {
        // Guard: the forbidden set is the entities; ArchUnitNET models enums as their own kind, so Classes() leaves them out.
        var names = EntityClasses().GetObjects(Architecture).Select(c => c.Name).ToList();

        names.ShouldContain("Provider");
        names.ShouldContain("Country");
        names.ShouldNotContain("EntityModel");
    }

    [Fact]
    public void InfrastructureExceptions_StillDependOnEntities()
    {
        foreach (var exception in EntityUsersOutsideDatabase)
        {
            Types().That().HaveFullName(exception).GetObjects(Architecture).ShouldHaveSingleItem();
            Types().That().HaveFullName(exception)
                .Should().NotDependOnAny(EntityClasses())
                .HasNoViolations(Architecture).ShouldBeFalse($"{exception} no longer uses entities; remove it from the exception list");
        }
    }

    [Fact]
    public void Domain_DoesNotDependOnInfrastructureFeaturesOrEfCore() =>
        Types().That().ResideInNamespaceMatching(NamespaceAndBelow(Domain))
            .Should().NotDependOnAny(Types().That()
                .ResideInNamespaceMatching(NamespaceAndBelow(Infrastructure))
                .Or().ResideInNamespaceMatching(NamespaceAndBelow(Features))
                .Or().ResideInNamespaceMatching("^Microsoft\\.EntityFrameworkCore(\\..*)?$"))
            .Because("Domain holds plain entities; Infrastructure and Features build on it, never the reverse")
            .Check(Architecture);

    [Fact]
    public void Endpoints_AreStaticClassesInsideFeatures() =>
        Classes().That().HaveNameEndingWith("Endpoint")
            .Should().ResideInNamespaceMatching($"^{Escape(Features)}\\..*$")
            .AndShould().BeAbstract().AndShould().BeSealed() // static class = abstract + sealed in IL
            .Check(Architecture);

    private static GivenTypesConjunction InfrastructureOutsideDatabase() =>
        Types().That().ResideInNamespaceMatching(NamespaceAndBelow(Infrastructure))
            .And().DoNotResideInNamespaceMatching(NamespaceAndBelow(Database))
            .And().DoNotHaveFullNameMatching($"^({string.Join('|', EntityUsersOutsideDatabase.Select(Regex.Escape))})$");

    private static GivenClassesConjunction EntityClasses() =>
        Classes().That().ResideInNamespaceMatching(NamespaceAndBelow(Domain));
}
