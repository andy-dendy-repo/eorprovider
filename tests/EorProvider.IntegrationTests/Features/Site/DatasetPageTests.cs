using System.Net;
using System.Text;
using System.Text.Json;
using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Database;

namespace EorProvider.IntegrationTests.Features.Site;

/// <summary>/dataset and its CSV/JSON downloads. Seed: <see cref="SiteSeed.Providers"/> plus one hidden provider.</summary>
public sealed class DatasetPageTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new();

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(SiteSeed.Providers);
        await _factory.SeedAsync(db => db.Providers.Add(new Provider
        {
            Name = "Hidden EOR",
            Slug = "hidden-eor",
            BasePriceUsd = 100,
            IsVisible = false,
            Services = [new() { ServiceId = ServiceSeed.Id("employer-of-record") }],
            UpdatedAt = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero), // later than every visible provider
        }));
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    // ---- page ----

    [Fact]
    public async Task Page_Get_Returns200IndexableWithOneH1AndCanonical()
    {
        var response = await GetAsync("/dataset");
        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        Html.H1Count(html).ShouldBe(1);
        Html.Canonical(html).ShouldBe("https://eorprovider.com/dataset");
        Html.Robots(html).ShouldBe("index, follow, max-snippet:-1, max-image-preview:large");
    }

    [Fact]
    public async Task Page_Get_LeadHasVisibleCountLicenseAndLastUpdatedFromVisibleProvidersOnly()
    {
        var lead = Html.Text(Html.Slice(await ReadAsync("/dataset"), "<p class=\"lead page-lead\">", "</p>"));

        lead.ShouldContain("A free, open dataset of 4 Employer of Record (EOR) providers");
        lead.ShouldContain("CC BY 4.0");
        lead.ShouldContain("Last updated 20 Nov 2026");
    }

    [Fact]
    public async Task Page_Get_LinksBothDownloadsAndLicense()
    {
        var html = await ReadAsync("/dataset");

        html.ShouldContain("href=\"/dataset/eor-providers.csv\"");
        html.ShouldContain("href=\"/dataset/eor-providers.json\"");
        html.ShouldContain("href=\"https://creativecommons.org/licenses/by/4.0/\" rel=\"license\"");
    }

    [Fact]
    public async Task Page_Get_ShowsSuggestedCitation() =>
        (await ReadAsync("/dataset")).ShouldContain(
            "EOR Provider (2026). EOR Provider dataset: Employer of Record providers compared. https://eorprovider.com/dataset. Licensed under CC BY 4.0.");

    [Fact]
    public async Task Page_MirrorsNotConfigured_ListsNoMirrors()
    {
        var html = await ReadAsync("/dataset");

        html.ShouldNotContain("also published on");
        using var jsonLd = Html.JsonLd(html);
        Html.Nodes(jsonLd, "Dataset").ShouldHaveSingleItem().TryGetProperty("sameAs", out _).ShouldBeFalse();
    }

    [Fact]
    public async Task Page_Get_JsonLdDatasetHasLicenseDateCreatorAndDownloads()
    {
        using var jsonLd = Html.JsonLd(await ReadAsync("/dataset"));
        var dataset = Html.Nodes(jsonLd, "Dataset").ShouldHaveSingleItem();

        dataset.GetProperty("url").GetString().ShouldBe("https://eorprovider.com/dataset");
        dataset.GetProperty("license").GetString().ShouldBe("https://creativecommons.org/licenses/by/4.0/");
        dataset.GetProperty("dateModified").GetString().ShouldBe("2026-11-20");
        dataset.GetProperty("isAccessibleForFree").GetBoolean().ShouldBeTrue();
        dataset.GetProperty("creator").GetProperty("@id").GetString().ShouldBe("https://eorprovider.com/#org");
        dataset.GetProperty("description").GetString()!.Length.ShouldBeInRange(50, 5000);
        dataset.GetProperty("variableMeasured").GetArrayLength().ShouldBe(13);
        dataset.GetProperty("distribution").EnumerateArray()
            .Select(d => (d.GetProperty("encodingFormat").GetString(), d.GetProperty("contentUrl").GetString()))
            .ShouldBe(
            [
                ("text/csv", "https://eorprovider.com/dataset/eor-providers.csv"),
                ("application/json", "https://eorprovider.com/dataset/eor-providers.json"),
            ]);
        Html.Nodes(jsonLd, "Organization").ShouldHaveSingleItem().GetProperty("@id").GetString().ShouldBe("https://eorprovider.com/#org");
    }

    [Fact]
    public async Task Page_Get_FooterShowsDataUpdated() =>
        (await ReadAsync("/dataset")).ShouldContain("Data updated <time datetime=\"2026-11-20\">");

    [Fact]
    public async Task AnyPage_Get_FooterLinksDataset() =>
        (await ReadAsync("/about")).ShouldContain("<a href=\"/dataset\">Open dataset (CSV, JSON)</a>");

    [Fact]
    public async Task Page_MirrorsConfigured_LinksThemAndListsThemAsSameAs()
    {
        await using var factory = new ApiFactory
        {
            DatasetGitHubUrl = "https://github.com/example/eor-dataset",
            DatasetHuggingFaceUrl = "https://huggingface.co/datasets/example/eor",
        };
        var html = await (await factory.CreateClient().GetAsync(new Uri("/dataset", UriKind.Relative), TestContext.Current.CancellationToken))
            .Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        html.ShouldContain("<a href=\"https://github.com/example/eor-dataset\" rel=\"noopener\">GitHub</a>");
        html.ShouldContain("<a href=\"https://huggingface.co/datasets/example/eor\" rel=\"noopener\">Hugging Face</a>");
        using var jsonLd = Html.JsonLd(html);
        Html.Nodes(jsonLd, "Dataset").ShouldHaveSingleItem().GetProperty("sameAs").EnumerateArray().Select(e => e.GetString())
            .ShouldBe(["https://github.com/example/eor-dataset", "https://huggingface.co/datasets/example/eor"]);
    }

    // ---- downloads ----

    [Fact]
    public async Task Csv_Get_ReturnsCsvAttachment()
    {
        var response = await GetAsync("/dataset/eor-providers.csv");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("text/csv");
        response.Content.Headers.ContentDisposition?.DispositionType.ShouldBe("attachment");
        response.Content.Headers.ContentDisposition?.FileName.ShouldBe("eor-providers.csv");
    }

    [Fact]
    public async Task Csv_Get_HasVisibleProvidersInEditorsOrder()
    {
        var bytes = await (await GetAsync("/dataset/eor-providers.csv")).Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken);
        var lines = Encoding.UTF8.GetString(bytes.AsSpan(3)).Split("\r\n", StringSplitOptions.RemoveEmptyEntries);

        lines.Length.ShouldBe(5); // header + Alpha, Beta, Legacy, Thin; never Hidden
        lines[1].ShouldBe(
            "alpha-eor,Alpha EOR,https://alpha.example,https://eorprovider.com/providers/alpha-eor,399,100,,OwnedEntities,2012,US,United States," +
            "employer-of-record,2026-11-01");
        lines.Skip(1).Select(l => l.Split(',')[1]).ShouldBe(["Alpha EOR", "Beta EOR", "Legacy EOR", "Thin Co"]);
        lines[3].ShouldStartWith(",Legacy EOR,,,999,"); // no slug: no provider page URL
    }

    [Fact]
    public async Task Json_Get_ReturnsJsonAttachmentWithMetadataAndVisibleProviders()
    {
        var response = await GetAsync("/dataset/eor-providers.json");
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        var root = json.RootElement;

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/json");
        response.Content.Headers.ContentDisposition?.FileName.ShouldBe("eor-providers.json");
        root.GetProperty("license").GetString().ShouldBe("CC BY 4.0");
        root.GetProperty("lastUpdated").GetString().ShouldBe("2026-11-20");
        root.GetProperty("providerCount").GetInt32().ShouldBe(4);
        root.GetProperty("providers").EnumerateArray().Select(p => p.GetProperty("name").GetString())
            .ShouldBe(["Alpha EOR", "Beta EOR", "Legacy EOR", "Thin Co"]);
    }

    private Task<HttpResponseMessage> GetAsync(string url) =>
        _factory.CreateClient().GetAsync(new Uri(url, UriKind.Relative), TestContext.Current.CancellationToken);

    private async Task<string> ReadAsync(string url) =>
        await (await GetAsync(url)).Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
}
