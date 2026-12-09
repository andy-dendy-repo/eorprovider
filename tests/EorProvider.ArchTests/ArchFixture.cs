using ArchUnitNET.Domain;
using ArchUnitNET.Loader;

namespace EorProvider.ArchTests;

/// <summary>The app assembly loaded once, plus the namespaces and helpers every rule shares.</summary>
public static class ArchFixture
{
    public const string Features = "EorProvider.Api.Features";
    public const string Infrastructure = "EorProvider.Api.Infrastructure";
    public const string Database = "EorProvider.Api.Infrastructure.Database";
    public const string Domain = "EorProvider.Api.Domain";

    /// <summary>Namespace of compiled <c>.cshtml</c> views (class names like <c>Features_Providers_GetProvider_ProviderPage</c>).</summary>
    public const string GeneratedViews = "AspNetCoreGeneratedDocument";

    public static Architecture Architecture { get; } = new ArchLoader().LoadAssemblies(typeof(Program).Assembly).Build();

    /// <summary>Regex-escapes a namespace (dots).</summary>
    public static string Escape(string ns) => ns.Replace(".", "\\.", StringComparison.Ordinal);

    /// <summary>Regex for <paramref name="ns"/> and every namespace below it.</summary>
    public static string NamespaceAndBelow(string ns) => $"^{Escape(ns)}(\\..*)?$";

    /// <summary>Slice namespaces (<c>Features.&lt;Area&gt;.&lt;Slice&gt;</c>) found in the app assembly.</summary>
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
}
