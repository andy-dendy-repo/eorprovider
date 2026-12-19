using System.Globalization;
using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Http.Extensions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.Api.Features.Providers.ListProviders;

/// <summary>
/// The listing at <c>/</c>: same filters, fixed order and paging as GET /api/providers (<see cref="ListProvidersQuery.Parse"/>
/// and <see cref="ListProvidersHandler"/>). Invalid input answers 400 with the form and its errors but no table. There is no
/// user-selectable sort: a request with a <c>sort</c> key from old links (any value, even empty) redirects permanently (301),
/// to the service page when the only other key is a single <c>service</c> that has one (<c>eor</c> alias included), otherwise
/// to the same URL without <c>sort</c> (see <see cref="OldSortRedirect"/>).
/// </summary>
public sealed class ProvidersPageModel(AppDbContext db, SiteSettings site) : PageModel
{
    /// <summary>Query keys the page reads and keeps in page links (the same names as <see cref="ListProvidersRequest"/>).</summary>
    private static readonly string[] QueryKeys =
        ["q", "country", "ownedEntity", "service", "entityModel", "minPrice", "maxPrice", "hasPrice", "minCountries", "page", "pageSize"];

    /// <summary>Raw query values, echoed back into the form.</summary>
    public ListProvidersRequest Input { get; private set; } = new(null, null, null, null, null, null, null, null, null, null, null);

    /// <summary>Countries listed by at least one provider, for the country multi-select.</summary>
    public IReadOnlyList<CountryOption> CountryOptions { get; private set; } = [];

    /// <summary>Services offered by at least one provider (plus any selected one), for the service checkboxes.</summary>
    public IReadOnlyList<ServiceOption> ServiceOptions { get; private set; } = [];

    /// <summary>Slugs of the services in the current filter (valid values only).</summary>
    public IReadOnlyList<string> SelectedServices { get; private set; } = [];

    /// <summary>
    /// The <c>country</c> values in the request (repeated keys or a comma list), trimmed, uppercased and de-duplicated,
    /// valid or not, so the form can check them and the filter round-trips.
    /// </summary>
    public IReadOnlyList<string> SelectedCountries { get; private set; } = [];

    /// <summary>
    /// Selected values that match no option (e.g. a code no provider lists, from a link), shown as extra checked boxes so the
    /// filter round-trips.
    /// </summary>
    public IReadOnlyList<string> UnlistedCountries =>
        SelectedCountries.Where(code => !CountryOptions.Any(o => o.Code == code)).ToList();

    /// <summary>
    /// Summary of the country filter for its closed dropdown: "Any country", one or two names in list order (as filters.js
    /// writes it), or a count.
    /// </summary>
    public string CountrySummary => SelectedCountries.Count switch
    {
        0 => "Any country",
        1 or 2 => string.Join(", ", UnlistedCountries.Concat(CountryOptions.Where(o => IsSelectedCountry(o.Code)).Select(o => o.Name))),
        var n => n.ToString(CultureInfo.InvariantCulture) + " countries",
    };

    public IReadOnlyDictionary<string, string[]> Errors { get; private set; } = new Dictionary<string, string[]>();

    /// <summary>Null when the input is invalid.</summary>
    public ProviderListResponse? Result { get; private set; }

    /// <summary>Number of monogram tints in site.css (<c>.mono-0</c> to <c>.mono-5</c>).</summary>
    private const int MonogramTints = 6;

    public SiteStats Stats { get; private set; } = new(0, 0, null, null, null, null);

    public string Lead { get; private set; } = string.Empty;

    public IReadOnlyList<ListingFaq> Faq { get; private set; } = [];

    public int TotalPages => Result is null || Result.Total == 0 ? 0 : (int)Math.Ceiling(Result.Total / (double)Result.PageSize);

    /// <summary>Query key of the removed user sort.</summary>
    private const string SortKey = "sort";

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        if (OldSortRedirect() is { } target)
        {
            return LocalRedirectPermanent(target);
        }

        Input = new ListProvidersRequest(
            Query("q"), Query("country"), Query("ownedEntity"), Query("service"), Query("entityModel"), Query("minPrice"),
            Query("maxPrice"), Query("hasPrice"), Query("minCountries"), Query("page"), Query("pageSize"));

        Stats = await SiteStatsQuery.LoadAsync(db, cancellationToken);
        CountryOptions = await ListProvidersHandler.LoadCountryOptionsAsync(db, cancellationToken);
        SelectedCountries = (Input.Country ?? string.Empty)
            .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(code => code.ToUpperInvariant())
            .Distinct(StringComparer.Ordinal)
            .ToList();
        SelectedServices = ListProvidersQuery.ParseServices(Input.Service, new());
        ServiceOptions = await ListProvidersHandler.LoadServiceOptionsAsync(db, SelectedServices.ToList(), cancellationToken);
        var leaders = await db.Providers.AsNoTracking()
            .Where(p => p.CountriesCovered != null)
            .OrderByDescending(p => p.CountriesCovered)
            .ThenBy(p => p.Name)
            .Take(3)
            .Select(p => new CoverageLeader(p.Name, p.Slug, p.CountriesCovered!.Value))
            .ToListAsync(cancellationToken);

        var (filter, errors) = ListProvidersQuery.Parse(Input);
        if (filter is null)
        {
            Errors = errors;
            Response.StatusCode = StatusCodes.Status400BadRequest;
        }
        else
        {
            Result = await ListProvidersHandler.HandleAsync(db, filter, cancellationToken);
        }

        ViewData[PageMeta.FullBleedKey] = true;
        Lead = ListingCopy.Lead(Stats);
        Faq = ListingCopy.Faq(Stats, leaders);
        ViewData[PageMeta.ViewDataKey] = new PageMeta(ListingCopy.Title(Stats.ProviderCount), ListingCopy.Description(Stats), "/")
        {
            Robots = Request.Query.Count > 0 ? PageMeta.NoIndexRobots : PageMeta.IndexRobots, // same input as the output-cache key ("/?" == "/")
            DataUpdated = Stats.LastUpdated,
            JsonLd = BuildJsonLd(),
        };
        return Page();
    }

    /// <summary>Whether <paramref name="code"/> is one of the selected countries.</summary>
    public bool IsSelectedCountry(string code) => SelectedCountries.Contains(code, StringComparer.Ordinal);

    public bool IsSelectedService(string slug) => SelectedServices.Contains(slug, StringComparer.Ordinal);

    /// <summary>Name of a service slug from <see cref="ServiceOptions"/>; the slug itself when unknown.</summary>
    public string ServiceName(string slug) => ServiceOptions.FirstOrDefault(o => o.Slug == slug)?.Name ?? slug;

    public string? Error(string key) => Errors.TryGetValue(key, out var messages) ? string.Join(" ", messages) : null;

    public string PageUrl(int page) => BuildUrl(("page", page == 1 ? null : page.ToString(CultureInfo.InvariantCulture)));

    /// <summary>Pages to show: first, last and a window of two around the current page; 0 marks a gap.</summary>
    public IReadOnlyList<int> PageWindow()
    {
        if (Result is null || TotalPages <= 1)
        {
            return [];
        }

        var pages = new List<int>();
        for (var page = 1; page <= TotalPages; page++)
        {
            if (page == 1 || page == TotalPages || Math.Abs(page - Result.Page) <= 2)
            {
                if (pages.Count > 0 && page - pages[^1] > 1)
                {
                    pages.Add(0);
                }

                pages.Add(page);
            }
        }

        return pages;
    }

    /// <summary>First letter or digit of <paramref name="name"/>, uppercased (invariant); <c>#</c> when there is none.</summary>
    public static string Monogram(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        foreach (var c in name)
        {
            if (char.IsLetterOrDigit(c))
            {
                return char.ToUpperInvariant(c).ToString();
            }
        }

        return "#";
    }

    /// <summary>
    /// Tint class for a monogram, stable across processes (sum of the UTF-16 code units mod the tint count;
    /// <see cref="string.GetHashCode()"/> is randomized per process).
    /// </summary>
    public static string MonogramClass(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var sum = 0;
        foreach (var c in name)
        {
            sum = (sum + c) % MonogramTints;
        }

        return "mono-" + sum.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>The coverage answer with provider names linked; the text is identical to <see cref="ListingCopy.CoverageAnswer"/>.</summary>
    public static IHtmlContent CoverageAnswerHtml(IReadOnlyList<CoverageLeader> leaders)
    {
        ArgumentNullException.ThrowIfNull(leaders);
        var html = new HtmlContentBuilder();
        html.Append(ListingCopy.CoverageAnswerPrefix);
        for (var i = 0; i < leaders.Count; i++)
        {
            html.Append(ListingCopy.Separator(i, leaders.Count));
            if (leaders[i].Slug is { } slug)
            {
                html.AppendHtml("<a href=\"/providers/").Append(slug).AppendHtml("\">").Append(leaders[i].Name).AppendHtml("</a>");
            }
            else
            {
                html.Append(leaders[i].Name);
            }

            html.Append(ListingCopy.CoverageCount(leaders[i]));
        }

        return html.Append(".");
    }

    /// <summary>
    /// Local redirect target for an old URL with a <c>sort</c> key; null without one. <c>/?service=eor&amp;sort=price</c> →
    /// <c>/services/employer-of-record</c>; anything else keeps the other keys in their order (repeated keys too) without
    /// <c>sort</c>: <c>/?country=DE&amp;sort=price</c> → <c>/?country=DE</c>, <c>/?sort=price</c> → <c>/</c>.
    /// </summary>
    private string? OldSortRedirect()
    {
        if (!Request.Query.ContainsKey(SortKey))
        {
            return null;
        }

        if (Request.Query.Count == 2
            && Request.Query.TryGetValue("service", out var service)
            && service.Count == 1
            && ListProvidersQuery.ParseServices(service[0], new()) is [var slug]
            && ServicePages.Find(slug) is { } page)
        {
            return page.Path;
        }

        var query = new QueryBuilder();
        foreach (var pair in new QueryStringEnumerable(Request.QueryString.Value))
        {
            var name = pair.DecodeName().ToString();
            if (!string.Equals(name, SortKey, StringComparison.OrdinalIgnoreCase))
            {
                query.Add(name, pair.DecodeValue().ToString());
            }
        }

        return "/" + query.ToQueryString().ToUriComponent();
    }

    private string? Query(string key) => Request.Query.TryGetValue(key, out var values) ? values.ToString() : null;

    /// <summary><c>/</c> plus the known non-empty query values, with <paramref name="overrides"/> applied (null removes a key).</summary>
    private string BuildUrl(params (string Key, string? Value)[] overrides)
    {
        var pairs = new List<KeyValuePair<string, string?>>();
        foreach (var key in QueryKeys)
        {
            var match = Array.FindIndex(overrides, o => o.Key == key);
            var value = match >= 0 ? overrides[match].Value : Query(key);
            if (!string.IsNullOrWhiteSpace(value))
            {
                pairs.Add(new(key, value));
            }
        }

        return "/" + QueryString.Create(pairs).ToUriComponent();
    }

    private string BuildJsonLd()
    {
        var home = site.Absolute("/");
        var orgId = home + "#org";
        var items = Result?.Items ?? [];
        var offset = Result is null ? 0 : (Result.Page - 1) * Result.PageSize;

        return JsonLd.Graph(
        [
            JsonLd.Node("WebSite",
                ("@id", home + "#website"), ("name", SiteSettings.SiteName), ("url", home),
                ("publisher", new Dictionary<string, object?> { ["@id"] = orgId })),
            JsonLd.Node("Organization",
                ("@id", orgId), ("name", SiteSettings.SiteName), ("url", home), ("email", SiteSettings.ContactEmail)),
            items.Count == 0 ? null : JsonLd.Node("ItemList",
                ("name", "Employer of Record (EOR) providers compared"),
                ("numberOfItems", items.Count),
                ("itemListElement", items.Select((item, index) => JsonLd.Node("ListItem",
                    ("position", offset + index + 1),
                    ("name", item.Name),
                    ("url", item.Slug is null ? null : site.Absolute($"/providers/{item.Slug}")))).ToList())),
            JsonLd.Node("FAQPage",
                ("mainEntity", Faq.Select(entry => JsonLd.Node("Question",
                    ("name", entry.Question),
                    ("acceptedAnswer", JsonLd.Node("Answer", ("text", entry.Answer))))).ToList())),
        ]);
    }
}
