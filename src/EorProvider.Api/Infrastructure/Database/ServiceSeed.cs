namespace EorProvider.Api.Infrastructure.Database;

/// <summary>
/// Services seeded into <c>Services</c> by migration (ids and slugs are stable: slugs are public filter values and URLs),
/// plus the old <c>ProviderServices</c> flag names still accepted as input. Edit by hand and add a migration.
/// </summary>
public static class ServiceSeed
{
    public sealed record Row(int Id, string Slug, string Name, int SortOrder);

    public static IReadOnlyList<Row> All { get; } =
    [
        new(1, "employer-of-record", "Employer of Record", 1),
        new(2, "contractor-of-record", "Contractor of record", 2),
        new(3, "contractor-management", "Contractor management", 3),
        new(4, "global-payroll", "Global payroll", 4),
        new(5, "peo", "PEO", 5),
        new(6, "visa-immigration", "Visa & immigration", 6),
        new(7, "benefits-administration", "Benefits administration", 7),
        new(8, "background-checks", "Background checks", 8),
        new(9, "equipment", "Equipment & device management", 9),
        new(10, "relocation", "Relocation", 10),
        new(11, "hris", "HRIS", 11),
        new(12, "compliance", "Compliance & misclassification protection", 12),
    ];

    /// <summary>
    /// Old input names still accepted → slug: the <c>ProviderServices</c> flag names (API and import input before the table existed)
    /// and the slug <c>eor</c> (renamed to <c>employer-of-record</c> in #18).
    /// </summary>
    public static IReadOnlyDictionary<string, string> LegacyAliases { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["Eor"] = "employer-of-record",
        ["ContractorOfRecord"] = "contractor-of-record",
        ["ContractorManagement"] = "contractor-management",
        ["GlobalPayroll"] = "global-payroll",
        ["Peo"] = "peo",
        ["VisaSponsorship"] = "visa-immigration",
    };

    /// <summary>Slugs in display order, e.g. for "use one of" messages.</summary>
    public static IReadOnlyList<string> Slugs { get; } = All.OrderBy(r => r.SortOrder).Select(r => r.Slug).ToArray();

    private static readonly Dictionary<string, Row> BySlug = All.ToDictionary(r => r.Slug, StringComparer.OrdinalIgnoreCase);

    /// <summary>The seeded slug for <paramref name="value"/> (a slug or a legacy name, trimmed, case-insensitive), or null.</summary>
    public static string? Resolve(string? value)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        if (BySlug.TryGetValue(trimmed, out var row))
        {
            return row.Slug;
        }

        return LegacyAliases.TryGetValue(trimmed, out var slug) ? slug : null;
    }

    /// <summary>The seeded id of <paramref name="slug"/> (or a legacy name); throws for an unknown value (code and seeds only, not user input).</summary>
    public static int Id(string slug) =>
        Resolve(slug) is { } resolved ? BySlug[resolved].Id : throw new ArgumentException($"Unknown service '{slug}'.", nameof(slug));
}
