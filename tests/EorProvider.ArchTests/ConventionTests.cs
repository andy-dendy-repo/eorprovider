using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using ArchUnitNET.Domain.Dependencies;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Routing;
using ModelContextProtocol.Server;
using static EorProvider.ArchTests.ArchFixture;

namespace EorProvider.ArchTests;

/// <summary>CLAUDE.md conventions that are checked by code rather than prose. Each rule has a guard proving it checks something.</summary>
public sealed partial class ConventionTests
{
    // ---- endpoints: a static class with one MapXxx(this IEndpointRouteBuilder) ----

    public static TheoryData<string> Endpoints()
    {
        var data = new TheoryData<string>();
        foreach (var type in EndpointTypes())
        {
            data.Add(type.FullName!);
        }

        return data;
    }

    [Fact]
    public void Endpoints_AreFound() =>
        EndpointTypes().Count().ShouldBeGreaterThanOrEqualTo(5);

    [Theory]
    [MemberData(nameof(Endpoints))]
    public void Endpoint_HasExactlyOnePublicStaticMapExtensionOnEndpointRouteBuilder(string endpoint)
    {
        var type = typeof(Program).Assembly.GetType(endpoint).ShouldNotBeNull();

        var map = type.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Where(m => m.Name.StartsWith("Map", StringComparison.Ordinal))
            .ShouldHaveSingleItem($"{endpoint} must have exactly one public static Map* method");
        map.IsDefined(typeof(ExtensionAttribute), inherit: false).ShouldBeTrue($"{map.Name} must be an extension method");
        map.GetParameters()[0].ParameterType.ShouldBe(typeof(IEndpointRouteBuilder));
    }

    // ---- no raw SQL in Features ----

    [Fact]
    public void Features_DoNotCallRawSqlApis() =>
        MethodsCalledFromFeatures().Where(m => RawSqlMethod().IsMatch(m.Name)).Select(m => m.Caller + " -> " + m.Name).ShouldBeEmpty(
            "queries go through LINQ; user input maps through a whitelist, never into SQL text");

    [Fact]
    public void Features_CallDetectionFindsAsNoTracking() =>
        // Guard: the same detection sees EF calls made inside async query methods of the slices.
        MethodsCalledFromFeatures().ShouldContain(m => m.Name.StartsWith("AsNoTracking", StringComparison.Ordinal));

    // ---- request/response types and records are sealed ----

    [Fact]
    public void RequestResponseAndRecordTypes_AreFound()
    {
        var names = RequestResponseAndRecordTypes().Select(t => t.Name).ToList();

        names.Count.ShouldBeGreaterThanOrEqualTo(5);
        names.ShouldContain("UpsertSourceItemRequest");
        names.ShouldContain("ProviderListResponse");
        names.ShouldContain("ProviderDetails"); // a record matched by being a record, not by its name
    }

    [Fact]
    public void RequestResponseAndRecordTypes_InFeatures_AreSealed() =>
        RequestResponseAndRecordTypes().Where(t => !t.IsSealed).Select(t => t.FullName).ShouldBeEmpty(
            "request/response shapes and records are leaf types; seal them");

    // ---- MCP tools: [McpServerToolType] XxxTool classes inside a slice ----

    [Fact]
    public void McpToolTypes_Public_AreFound() =>
        McpToolTypes().Where(t => !IsUnderAdmin(t)).Select(t => t.Name).ShouldBe(["GetProviderTool", "ListProvidersTool"], ignoreOrder: true);

    [Fact]
    public void McpToolTypes_Admin_AreFound() =>
        McpToolTypes().Where(IsUnderAdmin).Select(t => t.Name).ShouldBe(
            [
                "AdminListProvidersTool", "EditProviderTool", "DeleteProviderTool", "ProviderVisibilityTool", "ProviderServicesTool",
                "ProviderPricesTool", "ProviderCountriesTool", "ProviderTermsTool", "ProviderRatingsTool", "ProviderAliasesTool",
            ],
            ignoreOrder: true);

    [Fact]
    public void McpToolTypes_UnderFeaturesAdmin_AreTheAdminToolSet() =>
        // McpToolSets splits by namespace: whatever lives under Features.Admin is served only on /api/admin/mcp.
        McpToolTypes().Where(t => IsUnderAdmin(t) != McpToolSets.IsAdminToolType(t)).Select(t => t.FullName).ShouldBeEmpty(
            "admin MCP tool types are exactly the [McpServerToolType] classes under Features.Admin");

    [Fact]
    public void McpToolMethods_NamedAdmin_LiveUnderFeaturesAdmin() =>
        McpToolMethods()
            .Where(m => m.Attribute.Name!.StartsWith("admin_", StringComparison.Ordinal) != IsUnderAdmin(m.Method.DeclaringType!))
            .Select(m => m.Method.DeclaringType!.FullName + "." + m.Method.Name + " (" + m.Attribute.Name + ")")
            .ShouldBeEmpty("admin_* tools live in Features.Admin.<Slice> (admin tool set); public tool types live outside Features.Admin and never use the admin_ prefix");

    [Fact]
    public void McpToolSets_IsAdminToolType_SeparatesAdminFromPublic()
    {
        // Guard: the split rule above is not vacuous; both sides of the namespace split are non-empty.
        McpToolTypes().Count(McpToolSets.IsAdminToolType).ShouldBeGreaterThan(0);
        McpToolTypes().Count(t => !McpToolSets.IsAdminToolType(t)).ShouldBeGreaterThan(0);
    }

    [Fact]
    public void McpToolTypes_AreNamedToolAndLiveInASlice()
    {
        var slices = Slices().Select(row => row.Data).ToList();

        McpToolTypes()
            .Where(t => !t.Name.EndsWith("Tool", StringComparison.Ordinal) || !slices.Contains(t.Namespace!))
            .Select(t => t.FullName)
            .ShouldBeEmpty("MCP tools live in the slice whose handler they call, as Features.<Area>.<Slice>.XxxTool");
    }

    [Fact]
    public void McpToolMethods_AreOnMcpToolTypes() =>
        // WithToolsFromAssembly only scans [McpServerToolType] classes; a [McpServerTool] method elsewhere is silently not exposed.
        typeof(Program).Assembly.GetTypes()
            .Where(t => !t.IsDefined(typeof(McpServerToolTypeAttribute), inherit: false))
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            .Where(m => m.IsDefined(typeof(McpServerToolAttribute), inherit: false))
            .Select(m => m.DeclaringType!.FullName + "." + m.Name)
            .ShouldBeEmpty();

    [Fact]
    public void McpToolMethods_Public_AreFoundOnToolTypes() =>
        // Guard: the detection above sees the attribute (3 public tools in 2 classes).
        McpToolMethods().Count(m => !IsUnderAdmin(m.Method.DeclaringType!)).ShouldBe(3);

    [Fact]
    public void McpToolMethods_Admin_AreFoundOnToolTypes() =>
        // 24 admin tools in 10 classes (one per admin API action).
        McpToolMethods().Count(m => IsUnderAdmin(m.Method.DeclaringType!)).ShouldBe(24);

    // ---- helpers ----

    private static IEnumerable<Type> McpToolTypes() =>
        typeof(Program).Assembly.GetTypes().Where(t => t.IsDefined(typeof(McpServerToolTypeAttribute), inherit: false));

    private static IEnumerable<(MethodInfo Method, McpServerToolAttribute Attribute)> McpToolMethods() =>
        McpToolTypes()
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            .Select(m => (Method: m, Attribute: m.GetCustomAttribute<McpServerToolAttribute>()))
            .Where(m => m.Attribute is not null)
            .Select(m => (m.Method, m.Attribute!));

    private static bool IsUnderAdmin(Type type) =>
        type.Namespace is { } ns && (ns == AdminFeatures || ns.StartsWith(AdminFeatures + ".", StringComparison.Ordinal));

    /// <summary>Written out (not <c>McpSetup.AdminToolsNamespace</c>) so the rule does not just repeat the production constant.</summary>
    private const string AdminFeatures = Features + ".Admin";

    private static IEnumerable<Type> EndpointTypes() =>
        typeof(Program).Assembly.GetTypes()
            .Where(t => t.IsClass && !t.IsNested && t.Name.EndsWith("Endpoint", StringComparison.Ordinal));

    /// <summary>Every method called from Features types (async state machines and lambdas included) and from slice views.</summary>
    private static List<(string Caller, string Name)> MethodsCalledFromFeatures()
    {
        var features = new Regex(NamespaceAndBelow(Features));
        return Architecture.Types
            .Where(t => features.IsMatch(t.Namespace.FullName)
                || t.FullName.StartsWith($"{GeneratedViews}.Features_", StringComparison.Ordinal))
            .SelectMany(t => t.Dependencies.OfType<MethodCallDependency>().Select(d => (t.FullName, d.TargetMember.Name)))
            .ToList();
    }

    private static IEnumerable<Type> RequestResponseAndRecordTypes() =>
        typeof(Program).Assembly.GetTypes()
            .Where(t => t.Namespace is { } ns && (ns == Features || ns.StartsWith($"{Features}.", StringComparison.Ordinal)))
            .Where(t => t.IsClass && !t.IsDefined(typeof(CompilerGeneratedAttribute), inherit: false))
            .Where(t => t.Name.EndsWith("Request", StringComparison.Ordinal)
                || t.Name.EndsWith("Response", StringComparison.Ordinal)
                || IsRecord(t));

    /// <summary>Record classes get a compiler-generated <c>&lt;Clone&gt;$</c> method.</summary>
    private static bool IsRecord(Type type) =>
        type.GetMethod("<Clone>$", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly) is not null;

    /// <summary>EF Core raw SQL entry points: FromSql/FromSqlRaw/FromSqlInterpolated, ExecuteSql*(Async), SqlQuery/SqlQueryRaw.</summary>
    [GeneratedRegex("^(FromSql|ExecuteSql|SqlQuery)")]
    private static partial Regex RawSqlMethod();
}
