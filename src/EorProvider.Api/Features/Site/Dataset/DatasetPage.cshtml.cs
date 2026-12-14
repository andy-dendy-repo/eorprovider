using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace EorProvider.Api.Features.Site.Dataset;

/// <summary>
/// <c>/dataset</c>: the open EOR provider dataset for Google Dataset Search and reusers: description, downloads (CSV, JSON),
/// columns, sourcing, CC BY 4.0 license, citation, mirrors and the last data change date, with schema.org <c>Dataset</c> JSON-LD.
/// </summary>
public sealed class DatasetPageModel(AppDbContext db, SiteSettings site, DatasetLinks links) : PageModel
{
    public const string MetaDescription =
        "Free, open dataset of Employer of Record providers: published EOR prices, country coverage and entity model. CSV and JSON downloads under CC BY 4.0.";

    public int ProviderCount { get; private set; }

    public DateOnly? LastUpdated { get; private set; }

    public DatasetLinks Links => links;

    public string PageUrl => site.Absolute(DatasetFiles.PagePath);

    public string HomeUrl => site.Absolute("/");

    /// <summary>Suggested citation, e.g. "EOR Provider (2026). EOR Provider dataset: ... https://eorprovider.com/dataset. CC BY 4.0."</summary>
    public string Citation =>
        $"{SiteSettings.SiteName} ({(LastUpdated ?? DateOnly.FromDateTime(DateTime.UtcNow)).Year}). {DatasetFiles.Name}. {PageUrl}. Licensed under {DatasetFiles.LicenseName}.";

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        var snapshot = await DatasetQuery.LoadAsync(db, site, cancellationToken);
        ProviderCount = snapshot.Rows.Count;
        LastUpdated = snapshot.LastUpdated;

        var home = site.Absolute("/");
        var org = new Dictionary<string, object?> { ["@id"] = home + "#org" };
        var modified = LastUpdated is { } date ? Display.IsoDate(date) : null;
        ViewData[PageMeta.ViewDataKey] = new PageMeta("Open EOR provider dataset: CSV and JSON | EOR Provider", MetaDescription, DatasetFiles.PagePath)
        {
            DataUpdated = LastUpdated,
            JsonLd = JsonLd.Graph(
            [
                JsonLd.Node("Organization",
                    ("@id", home + "#org"), ("name", SiteSettings.SiteName), ("url", home), ("email", SiteSettings.ContactEmail)),
                JsonLd.Node("Dataset",
                    ("@id", PageUrl + "#dataset"),
                    ("name", DatasetFiles.Name),
                    ("description", DatasetFiles.Description),
                    ("url", PageUrl),
                    ("sameAs", links.All.ToList()),
                    ("keywords", new List<string> { "Employer of Record", "EOR", "EOR pricing", "global employment", "global payroll", "PEO", "HR" }),
                    ("license", DatasetFiles.LicenseUrl),
                    ("isAccessibleForFree", true),
                    ("creator", org),
                    ("publisher", org),
                    ("dateModified", modified),
                    ("spatialCoverage", "Worldwide"),
                    ("variableMeasured", DatasetFiles.Columns.Select(c => (object)JsonLd.Node("PropertyValue", ("name", c.Column), ("description", c.Description))).ToList()),
                    ("distribution", new List<object>
                    {
                        JsonLd.Node("DataDownload", ("encodingFormat", "text/csv"), ("contentUrl", site.Absolute(DatasetFiles.CsvPath))),
                        JsonLd.Node("DataDownload", ("encodingFormat", "application/json"), ("contentUrl", site.Absolute(DatasetFiles.JsonPath))),
                    })),
            ]),
        };
    }
}
