using ArchUnitNET.xUnitV3;
using Microsoft.AspNetCore.Mvc.RazorPages;
using static ArchUnitNET.Fluent.ArchRuleDefinition;
using static EorProvider.ArchTests.ArchFixture;

namespace EorProvider.ArchTests;

/// <summary>
/// Razor Pages live in the slices (<c>RootDirectory = "/Features"</c>). Page models are covered by the slice rule through their
/// namespace; compiled <c>.cshtml</c> views are not (Razor puts them in <c>AspNetCoreGeneratedDocument</c>), so views get their own rule.
/// </summary>
public sealed class RazorPagesTests
{
    /// <summary>View class prefix (e.g. <c>Features_Providers_GetProvider_</c>) and its slice namespace, for every slice view.</summary>
    public static TheoryData<string, string> SliceViews()
    {
        var data = new TheoryData<string, string>();
        foreach (var parts in typeof(Program).Assembly.GetTypes()
                     .Where(t => t.Namespace == GeneratedViews && !t.IsNested)
                     .Select(t => t.Name.Split('_'))
                     .Where(parts => parts.Length >= 4 && parts[0] == "Features" && parts[1] != "Shared" && parts[1].Length > 0)
                     .DistinctBy(parts => (parts[1], parts[2])))
        {
            data.Add($"Features_{parts[1]}_{parts[2]}_", $"{Features}.{parts[1]}.{parts[2]}");
        }

        return data;
    }

    [Fact]
    public void PageModels_ResideInFeatureSlicesAndEndWithPageModel() =>
        Classes().That().AreAssignableTo(typeof(PageModel))
            .Should().ResideInNamespaceMatching($"^{Escape(Features)}\\.[^.]+\\.[^.]+$")
            .AndShould().HaveNameEndingWith("PageModel")
            .Because("a page belongs to exactly one slice, next to its query")
            .Check(Architecture);

    [Fact]
    public void PageModels_AreFoundByTheRule() =>
        Classes().That().AreAssignableTo(typeof(PageModel)).GetObjects(Architecture).Count().ShouldBeGreaterThanOrEqualTo(4);

    [Fact]
    public void PageModels_AreCheckedBySliceRule()
    {
        var slices = ArchFixture.Slices().Select(row => row.Data).ToList();

        typeof(Program).Assembly.GetTypes()
            .Where(t => t.IsSubclassOf(typeof(PageModel)))
            .ShouldAllBe(t => slices.Contains(t.Namespace!));
    }

    [Fact]
    public void SliceViews_AreFoundForEveryPage() =>
        SliceViews().Select(row => row.Data.Item2).ShouldBe(
            [
                $"{Features}.Admin.ContactMessages", $"{Features}.Admin.DeleteProvider", $"{Features}.Admin.EditProvider", $"{Features}.Admin.ListProviders", $"{Features}.Admin.Login",
                $"{Features}.Admin.ProviderAliases", $"{Features}.Admin.ProviderCountries", $"{Features}.Admin.ProviderPrices", $"{Features}.Admin.ProviderRatings",
                $"{Features}.Admin.ProviderServices", $"{Features}.Admin.ProviderTerms", $"{Features}.Admin.ProviderVisibility",
                $"{Features}.Providers.GetProvider", $"{Features}.Providers.ListProviders", $"{Features}.Services.GetService", $"{Features}.Site.About", $"{Features}.Site.Contact", $"{Features}.Site.Dataset", $"{Features}.Site.Developers", $"{Features}.Site.NotFound",
            ],
            ignoreOrder: true);

    [Theory]
    [MemberData(nameof(SliceViews))]
    public void SliceView_DoesNotDependOnOtherSlices(string viewPrefix, string slice) =>
        Types().That().HaveFullNameMatching($"^{GeneratedViews}\\.{viewPrefix}")
            .Should().NotDependOnAny(Types().That()
                .ResideInNamespaceMatching($"^{Escape(Features)}\\..*$")
                .And().DoNotResideInNamespaceMatching(NamespaceAndBelow(slice)))
            .Because("a page's markup may only use its own slice; share code via Infrastructure instead")
            .Check(Architecture);

    [Fact]
    public void SharedViews_DoNotDependOnFeatures() =>
        Types().That().HaveFullNameMatching($"^{GeneratedViews}\\.Features_(Shared_|_)")
            .Should().NotDependOnAny(Types().That().ResideInNamespaceMatching(NamespaceAndBelow(Features)))
            .Because("the layout, _ViewImports and _ViewStart are shared by every slice")
            .Check(Architecture);
}
