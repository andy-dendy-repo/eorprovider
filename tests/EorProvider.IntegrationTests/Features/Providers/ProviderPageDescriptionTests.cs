using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using EorProvider.Api.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.IntegrationTests.Features.Providers;

/// <summary>
/// The editor-written <c>Provider.Description</c> on the provider page: paragraphs under the name (first one is the lead),
/// HTML-encoded, template lead when empty; never in the public API or MCP. Seed: <see cref="SiteSeed"/> with Alpha's
/// description (markup and three paragraphs) and Beta's whitespace-only one, set before the first (cached) page request.
/// </summary>
public sealed partial class ProviderPageDescriptionTests : IAsyncLifetime
{
    private const string AlphaDescription = "Alpha <b>hires</b> & pays in 100 countries.\n\nSecond paragraph, unique-marker-7351.\n\nThird paragraph.";

    private readonly ApiFactory _factory = new();

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(SiteSeed.Providers);
        await SetDescriptionAsync("alpha-eor", AlphaDescription);
        await SetDescriptionAsync("beta-eor", " \n\n  ");
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    [Fact]
    public async Task Get_WithDescription_FirstParagraphIsTheLead()
    {
        var html = await ReadAsync("/providers/alpha-eor");

        LeadParagraphs(html).ShouldHaveSingleItem().ShouldBe("Alpha &lt;b&gt;hires&lt;/b&gt; &amp; pays in 100 countries.");
    }

    [Fact]
    public async Task Get_WithDescription_RendersOtherParagraphsAsPlainParagraphs()
    {
        var html = await ReadAsync("/providers/alpha-eor");

        html.ShouldContain("<p>Second paragraph, unique-marker-7351.</p>", Case.Sensitive);
        html.ShouldContain("<p>Third paragraph.</p>", Case.Sensitive);
    }

    [Fact]
    public async Task Get_WithDescription_IsHtmlEncoded() =>
        (await ReadAsync("/providers/alpha-eor")).ShouldNotContain("<b>hires</b>", Case.Sensitive);

    [Fact]
    public async Task Get_WithDescription_ReplacesTemplateLead() =>
        (await ReadAsync("/providers/alpha-eor")).ShouldNotContain(">Alpha EOR is an Employer of Record provider", Case.Sensitive);

    [Fact]
    public async Task Get_WithDescription_ShownOnlyInTheBody()
    {
        // Meta description and JSON-LD keep the template text; the description is page copy only.
        var html = await ReadAsync("/providers/alpha-eor");

        Regex.Count(html, "unique-marker-7351").ShouldBe(1);
    }

    [Fact]
    public async Task Get_WhitespaceOnlyDescription_FallsBackToTemplateLead() =>
        LeadParagraphs(await ReadAsync("/providers/beta-eor")).ShouldHaveSingleItem()
            .ShouldStartWith("Beta EOR is an Employer of Record provider", Case.Sensitive);

    [Fact]
    public async Task Get_NoDescription_FallsBackToTemplateLead() =>
        LeadParagraphs(await ReadAsync("/providers/thin-co")).ShouldHaveSingleItem()
            .ShouldStartWith("Thin", Case.Sensitive);

    [Fact]
    public async Task GetApi_WithDescription_HasNoDescription()
    {
        var body = await ReadAsync("/api/providers/alpha-eor");

        body.ShouldNotContain("unique-marker-7351");
        JsonDocument.Parse(body).RootElement.TryGetProperty("description", out _).ShouldBeFalse();
    }

    [Fact]
    public async Task McpGetProvider_WithDescription_HasNoDescription()
    {
        await using var client = await Mcp.ConnectAsync(_factory);

        var result = await Mcp.CallAsync(client, "get_eor_provider", new Dictionary<string, object?> { ["slug"] = "alpha-eor" });

        JsonSerializer.Serialize(Mcp.Structured(result)).ShouldNotContain("unique-marker-7351");
    }

    private Task<int> SetDescriptionAsync(string slug, string description) =>
        _factory.QueryAsync(db => db.Providers.Where(p => p.Slug == slug).ExecuteUpdateAsync(s => s.SetProperty(p => p.Description, description)));

    private async Task<string> ReadAsync(string url)
    {
        var response = await _factory.CreateClient().GetAsync(new Uri(url, UriKind.Relative), TestContext.Current.CancellationToken);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, url);
        return body;
    }

    private static List<string> LeadParagraphs(string html) =>
        LeadPattern().Matches(html).Select(m => m.Groups[1].Value.Trim()).ToList();

    [GeneratedRegex("<p class=\"lead page-lead\">(.*?)</p>", RegexOptions.Singleline)]
    private static partial Regex LeadPattern();
}
