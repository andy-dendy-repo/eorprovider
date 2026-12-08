using ArchUnitNET.Domain;
using ArchUnitNET.Loader;
using ArchUnitNET.xUnitV3;
using static ArchUnitNET.Fluent.ArchRuleDefinition;

namespace EorProvider.ArchTests;

public sealed class VerticalSliceTests
{
    private const string Features = "EorProvider.Api.Features";
    private const string Infrastructure = "EorProvider.Api.Infrastructure";

    private static readonly Architecture Architecture =
        new ArchLoader().LoadAssemblies(typeof(Program).Assembly).Build();

    public static TheoryData<string> Slices()
    {
        var data = new TheoryData<string>();
        foreach (var ns in typeof(Program).Assembly.GetTypes()
                     .Select(t => t.Namespace)
                     .OfType<string>()
                     .Where(ns => ns.StartsWith($"{Features}.", StringComparison.Ordinal))
                     .Select(ns => string.Join('.', ns.Split('.').Take(5))) // Features.<Area>.<Slice>
                     .Where(ns => ns.Split('.').Length == 5)
                     .Distinct())
        {
            data.Add(ns);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Slices))]
    public void Slice_DoesNotDependOnOtherSlices(string slice) =>
        Types().That().ResideInNamespaceMatching($"^{Escape(slice)}(\\..*)?$")
            .Should().NotDependOnAny(Types().That()
                .ResideInNamespaceMatching($"^{Escape(Features)}\\..*$")
                .And().DoNotResideInNamespaceMatching($"^{Escape(slice)}(\\..*)?$"))
            .Because("each slice is self-contained; share code via Infrastructure instead")
            .Check(Architecture);

    [Fact]
    public void Infrastructure_DoesNotDependOnFeatures() =>
        Types().That().ResideInNamespaceMatching($"^{Escape(Infrastructure)}(\\..*)?$")
            .Should().NotDependOnAny(Types().That().ResideInNamespaceMatching($"^{Escape(Features)}(\\..*)?$"))
            .Check(Architecture);

    [Fact]
    public void Endpoints_AreStaticClassesInsideFeatures() =>
        Classes().That().HaveNameEndingWith("Endpoint")
            .Should().ResideInNamespaceMatching($"^{Escape(Features)}\\..*$")
            .AndShould().BeAbstract().AndShould().BeSealed() // static class = abstract + sealed in IL
            .Check(Architecture);

    private static string Escape(string ns) => ns.Replace(".", "\\.", StringComparison.Ordinal);
}
