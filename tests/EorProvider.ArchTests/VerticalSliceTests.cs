using System.Linq.Expressions;
using System.Reflection;
using System.Text.RegularExpressions;
using ArchUnitNET.Fluent.Syntax.Elements.Types;
using ArchUnitNET.Fluent.Syntax.Elements.Types.Classes;
using ArchUnitNET.xUnitV3;
using EorProvider.Api.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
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
        // Guard: the forbidden set is the entities (DbSet types), not Domain rule classes; ArchUnitNET models enums as their own kind, so Classes() leaves them out.
        var names = EntityClasses().GetObjects(Architecture).Select(c => c.Name).ToList();

        names.ShouldContain("Provider");
        names.ShouldContain("Country");
        names.ShouldNotContain("EntityModel");
        names.ShouldNotContain("PriceRules");
        names.ShouldNotContain("ServicePages");
    }

    [Fact]
    public void Domain_DoesNotDependOnInfrastructureFeaturesEfCoreOrAspNetCore() =>
        DomainTypes()
            .Should().NotDependOnAny(ForbiddenForDomain())
            .Because("Domain holds plain entities and pure rules; Infrastructure and Features build on it, never the reverse")
            .Check(Architecture);

    [Theory]
    [InlineData(Database, EfCore)]
    [InlineData(Infrastructure + ".Web", AspNetCore)]
    public void ForbiddenForDomain_CatchesExternalFrameworkDependencies(string subjects, string framework)
    {
        // Guard: framework types are only referenced, not loaded, so Types() alone never matches them (the old EF Core clause
        // was vacuous); Types(true) includes referenced types. Database plumbing uses EF Core and web helpers use ASP.NET Core.
        var rule = Types().That().ResideInNamespaceMatching(NamespaceAndBelow(subjects));
        rule.GetObjects(Architecture).ShouldNotBeEmpty();
        rule.Should().NotDependOnAny(Types(true).That().ResideInNamespaceMatching(framework))
            .HasNoViolations(Architecture).ShouldBeFalse();
    }

    [Fact]
    public void Infrastructure_PublicMembers_DoNotExposeDomainSpecifications() =>
        SpecificationMembers(Infrastructure).ShouldBeEmpty(
            "Expression<Func<DomainType, bool>> specifications are business rules and live in Domain; Infrastructure only loads data");

    [Fact]
    public void SpecificationMembers_FindsDomainSpecifications()
    {
        // Guard: the reflection scan detects real specifications (static property and static methods) where they belong.
        var found = SpecificationMembers(Domain);

        found.ShouldContain("EorProvider.Api.Domain.Provider.Indexable");
        found.ShouldContain("EorProvider.Api.Domain.ServicePages.Offering");
        found.ShouldContain("EorProvider.Api.Domain.ServicePages.ComparablePrice");
    }

    [Fact]
    public void Endpoints_AreStaticClassesInsideFeatures() =>
        Classes().That().HaveNameEndingWith("Endpoint")
            .Should().ResideInNamespaceMatching($"^{Escape(Features)}\\..*$")
            .AndShould().BeAbstract().AndShould().BeSealed() // static class = abstract + sealed in IL
            .Check(Architecture);

    private static GivenTypesConjunction InfrastructureOutsideDatabase() =>
        Types().That().ResideInNamespaceMatching(NamespaceAndBelow(Infrastructure))
            .And().DoNotResideInNamespaceMatching(NamespaceAndBelow(Database));

    private const string EfCore = "^Microsoft\\.EntityFrameworkCore(\\..*)?$";
    private const string AspNetCore = "^Microsoft\\.AspNetCore(\\..*)?$";

    private static GivenTypesConjunction DomainTypes() =>
        Types().That().ResideInNamespaceMatching(NamespaceAndBelow(Domain));

    private static GivenTypesConjunction ForbiddenForDomain() =>
        Types(true).That()
            .ResideInNamespaceMatching(NamespaceAndBelow(Infrastructure))
            .Or().ResideInNamespaceMatching(NamespaceAndBelow(Features))
            .Or().ResideInNamespaceMatching(EfCore)
            .Or().ResideInNamespaceMatching(AspNetCore);

    /// <summary>
    /// Public members (properties, fields, method return types; static or instance) of types in <paramref name="ns"/> and below
    /// whose type is <c>Expression&lt;Func&lt;T, bool&gt;&gt;</c> with <c>T</c> a Domain type, as <c>Namespace.Type.Member</c>.
    /// </summary>
    private static List<string> SpecificationMembers(string ns)
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;
        var pattern = new Regex(NamespaceAndBelow(ns));

        return typeof(Program).Assembly.GetTypes()
            .Where(t => t.Namespace is not null && pattern.IsMatch(t.Namespace))
            .SelectMany(t => t.GetMembers(flags).Select(m => (Member: m, Type: MemberType(m))))
            .Where(x => x.Type is not null && IsDomainSpecification(x.Type))
            .Select(x => $"{x.Member.DeclaringType!.FullName}.{x.Member.Name}")
            .Distinct()
            .ToList();
    }

    private static Type? MemberType(MemberInfo member) => member switch
    {
        PropertyInfo p => p.PropertyType,
        FieldInfo f => f.FieldType,
        MethodInfo m => m.ReturnType,
        _ => null,
    };

    private static bool IsDomainSpecification(Type type)
    {
        if (!type.IsGenericType || type.GetGenericTypeDefinition() != typeof(Expression<>))
        {
            return false;
        }

        var func = type.GetGenericArguments()[0];
        if (!func.IsGenericType || func.GetGenericTypeDefinition() != typeof(Func<,>))
        {
            return false;
        }

        var args = func.GetGenericArguments();
        return args[1] == typeof(bool) && args[0].Namespace is { } argNs && Regex.IsMatch(argNs, NamespaceAndBelow(Domain));
    }

    /// <summary>The entities: Domain classes mapped by a <c>DbSet</c> on <c>AppDbContext</c> (rule classes such as <c>PriceRules</c> are not).</summary>
    private static GivenClassesConjunction EntityClasses() =>
        Classes().That().ResideInNamespaceMatching(NamespaceAndBelow(Domain))
            .And().HaveFullNameMatching($"^({string.Join('|', EntityTypeNames().Select(Regex.Escape))})$");

    private static IEnumerable<string> EntityTypeNames() =>
        typeof(AppDbContext).GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.PropertyType.IsGenericType && p.PropertyType.GetGenericTypeDefinition() == typeof(DbSet<>))
            .Select(p => p.PropertyType.GetGenericArguments()[0].FullName!);
}
