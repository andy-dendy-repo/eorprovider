using System.ComponentModel;
using System.Globalization;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace EorProvider.Api.Features.Providers.ListProviders;

/// <summary>
/// MCP tools over the listing: <c>search_eor_providers</c> (same filters, sort and validation as GET /api/providers, via
/// <see cref="ListProvidersQuery.Parse"/>) and <c>list_eor_countries</c>. Invalid input becomes a tool error listing the valid values.
/// </summary>
[McpServerToolType]
public static class ListProvidersTool
{
    public const string SearchName = "search_eor_providers";
    public const string CountriesName = "list_eor_countries";

    /// <summary>Default page size for agents (smaller than the JSON API's <see cref="ListProvidersQuery.DefaultPageSize"/>).</summary>
    public const int DefaultPageSize = 20;

    /// <summary>Valid <c>services</c> values: the slugs of <see cref="Infrastructure.Database.ServiceSeed"/>, in display order.</summary>
    public const string ServiceNames =
        "employer-of-record, contractor-of-record, contractor-management, global-payroll, peo, visa-immigration, benefits-administration, "
        + "background-checks, equipment, relocation, hris, compliance";

    /// <summary>Valid <c>entityModels</c> values: <see cref="Domain.EntityModel"/> names.</summary>
    public const string EntityModelNames = "Unknown, OwnedEntities, Partner, Hybrid, Aggregator";

    /// <summary>Tool parameter name for each <see cref="ListProvidersRequest"/> query name whose name differs.</summary>
    private static readonly Dictionary<string, string> ParameterNames = new(StringComparer.Ordinal)
    {
        ["q"] = "text",
        ["country"] = "countries",
        ["service"] = "services",
        ["entityModel"] = "entityModels",
    };

    [McpServerTool(
        Name = SearchName, Title = "Search EOR providers",
        ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false, UseStructuredContent = true)]
    [Description(
        "Search and filter Employer of Record (EOR) providers. All filters are optional and combine with AND. "
        + "Returns one page of providers with published price, country count, entity model, services and the pageUrl to cite. "
        + "A null value means the provider does not publish it. Use get_eor_provider with an item's slug for full details.")]
    public static async Task<ProviderSearchResult> SearchAsync(
        AppDbContext db,
        SiteSettings site,
        [Description("Provider name or alias to search for (case-insensitive substring), e.g. 'deel'.")] string? text = null,
        [Description("ISO 3166-1 alpha-2 country codes, e.g. [\"US\", \"DE\"]; the provider must cover all of them (max 10). See list_eor_countries.")]
        string[]? countries = null,
        [Description("Only with countries: true = every country must be covered through the provider's own entity (not a partner).")]
        bool? ownedEntity = null,
        [Description("Required services (provider must offer all). Values: " + ServiceNames
            + ". Old names such as GlobalPayroll are also accepted.")]
        string[]? services = null,
        [Description("Allowed entity models (any of them). Values: " + EntityModelNames + ".")] string[]? entityModels = null,
        [Description("Minimum base EOR price in USD per employee per month (providers without a published price are excluded).")]
        int? minPrice = null,
        [Description("Maximum base EOR price in USD per employee per month (providers without a published price are excluded).")]
        int? maxPrice = null,
        [Description("true = only providers that publish an EOR price; false = only those that don't.")] bool? hasPrice = null,
        [Description("Minimum number of countries covered.")] int? minCountries = null,
        [Description("Sort key: name, price, countries, founded or completeness (number of published facts: price, coverage, company facts, terms, ratings); prefix with '-' for descending, e.g. '-price'. Default '-completeness' (most complete data first). Missing values sort last.")]
        string? sort = null,
        [Description("Page number, from 1.")] int? page = null,
        [Description("Items per page, 1 to 200. Default 20.")] int? pageSize = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(site);

        var request = new ListProvidersRequest(
            text,
            Join(countries),
            Format(ownedEntity),
            Join(services),
            Join(entityModels),
            Format(minPrice),
            Format(maxPrice),
            Format(hasPrice),
            Format(minCountries),
            sort,
            Format(page),
            Format(pageSize ?? DefaultPageSize));

        var (filter, errors) = ListProvidersQuery.Parse(request);
        if (filter is null)
        {
            throw new McpException(ErrorMessage(errors));
        }

        var response = await ListProvidersHandler.HandleAsync(db, filter, cancellationToken);
        return new ProviderSearchResult(
            response.Total,
            response.Page,
            response.PageSize,
            response.Items.Select(p => new ProviderSearchItem(
                p.Slug,
                p.Name,
                p.Slug is null ? null : site.Absolute($"/providers/{p.Slug}"),
                p.Website,
                p.BasePriceUsd,
                p.CountriesCovered,
                p.FoundedYear,
                p.HeadquartersCountry,
                p.HeadquartersCountryName,
                p.EntityModel,
                p.Services,
                p.OwnedEntities,
                p.UpdatedAt)).ToList());
    }

    [McpServerTool(
        Name = CountriesName, Title = "List covered countries",
        ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false, UseStructuredContent = true)]
    [Description(
        "List the countries at least one provider covers, as ISO 3166-1 alpha-2 code and English name. "
        + "Use the codes for the countries filter of search_eor_providers.")]
    public static async Task<IReadOnlyList<CountryOption>> ListCountriesAsync(AppDbContext db, CancellationToken cancellationToken = default) =>
        await ListProvidersHandler.LoadCountryOptionsAsync(db, cancellationToken);

    /// <summary>One line per invalid parameter, <c>name: message</c>, using the tool's parameter names.</summary>
    public static string ErrorMessage(IReadOnlyDictionary<string, string[]> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);
        return "Invalid arguments:\n" + string.Join('\n', errors.Select(error =>
            $"{ParameterNames.GetValueOrDefault(error.Key, error.Key)}: {ToolWording(string.Join(' ', error.Value))}"));
    }

    /// <summary>Rewords the JSON API's messages where they describe query-string syntax rather than the tool's typed parameters.</summary>
    private static string ToolWording(string message) => message
        .Replace("codes separated by commas, e.g. US,DE.", "codes, e.g. [\"US\", \"DE\"].", StringComparison.Ordinal)
        .Replace("together with country.", "together with countries.", StringComparison.Ordinal);

    private static string? Join(string[]? values) => values is null or { Length: 0 } ? null : string.Join(',', values);

    private static string? Format(int? value) => value?.ToString(CultureInfo.InvariantCulture);

    private static string? Format(bool? value) => value switch
    {
        true => "true",
        false => "false",
        null => null,
    };
}
