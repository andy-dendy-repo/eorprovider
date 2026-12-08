using System.Net;
using EorProvider.Api.Infrastructure.Database.Entities;
using EorProvider.Api.Infrastructure.Web;

namespace EorProvider.IntegrationTests.Features.Providers;

/// <summary>The provider page at <c>/providers/{slug}</c>. Seed: <see cref="SiteSeed"/> plus a provider whose name contains a script tag.</summary>
public sealed class ProviderPageTests : IAsyncLifetime
{
    private const string EvilName = "Evil </script><script>alert(1)</script>";

    private readonly ApiFactory _factory = new();

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(db =>
        {
            SiteSeed.Providers(db);
            db.Providers.Add(new Provider
            {
                Name = EvilName,
                Slug = "evil",
                Website = "javascript:alert(1)",
                BasePriceUsd = 100,
                CountriesCovered = 10,
                UpdatedAt = SiteSeed.AlphaUpdated,
            });
        });
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    [Fact]
    public async Task Get_KnownSlug_Returns200WithExactlyOneH1()
    {
        var html = await GetOkAsync("/providers/alpha-eor");

        Html.H1Count(html).ShouldBe(1);
        html.ShouldContain("<h1 class=\"page-title\">Alpha EOR</h1>");
    }

    [Fact]
    public async Task Get_KnownSlug_LeadAnswersPriceAndCoverage() =>
        (await GetOkAsync("/providers/alpha-eor")).ShouldContain(
            "Alpha EOR is an Employer of Record provider headquartered in the United States. " +
            "EOR starts at $399 per employee per month (checked 15 Oct 2026) and covers 100 countries.");

    [Fact]
    public async Task Get_KnownSlug_HasSelfCanonicalAndIndexRobots()
    {
        var html = await GetOkAsync("/providers/alpha-eor");

        Html.Canonical(html).ShouldBe("https://eorprovider.com/providers/alpha-eor");
        Html.Robots(html).ShouldBe(PageMeta.IndexRobots);
    }

    [Fact]
    public async Task Get_QueryString_KeepsCleanCanonical() =>
        Html.Canonical(await GetOkAsync("/providers/alpha-eor?utm_source=x")).ShouldBe("https://eorprovider.com/providers/alpha-eor");

    [Fact]
    public async Task Get_KnownSlug_FaqJsonLdIsValidAndMatchesData()
    {
        using var jsonLd = Html.JsonLd(await GetOkAsync("/providers/alpha-eor"));

        var answers = Html.Nodes(jsonLd, "FAQPage").ShouldHaveSingleItem().GetProperty("mainEntity").EnumerateArray()
            .ToDictionary(q => q.GetProperty("name").GetString()!, q => q.GetProperty("acceptedAnswer").GetProperty("text").GetString());
        answers["How much does Alpha EOR cost?"].ShouldBe("Alpha EOR publishes an EOR price from $399 per employee per month (checked 15 Oct 2026).");
        answers["Does Alpha EOR require a deposit?"].ShouldBe("Yes. Alpha EOR requires a deposit: One month of salary.");
    }

    [Fact]
    public async Task Get_PricedProvider_JsonLdHasOrganizationServiceAndBreadcrumb()
    {
        using var jsonLd = Html.JsonLd(await GetOkAsync("/providers/alpha-eor"));

        var org = Html.Nodes(jsonLd, "Organization").ShouldHaveSingleItem();
        org.GetProperty("url").GetString().ShouldBe("https://alpha.example");
        org.GetProperty("alternateName")[0].GetString().ShouldBe("alpha global");
        var offer = Html.Nodes(jsonLd, "Service").ShouldHaveSingleItem().GetProperty("offers");
        offer.GetProperty("price").GetInt32().ShouldBe(399);
        offer.GetProperty("url").GetString().ShouldBe("https://alpha.example/pricing");
        Html.Nodes(jsonLd, "BreadcrumbList").ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Get_ThinProvider_IsNoIndexWithoutServiceOrFaq()
    {
        var html = await GetOkAsync("/providers/thin-co");
        using var jsonLd = Html.JsonLd(html);

        Html.Robots(html).ShouldBe("noindex, follow");
        Html.Nodes(jsonLd, "Service").ShouldBeEmpty();
        Html.Nodes(jsonLd, "FAQPage").ShouldBeEmpty();
    }

    [Fact]
    public async Task Get_NameWithScriptTag_IsEscapedInHtmlAndJsonLd()
    {
        var html = await GetOkAsync("/providers/evil");

        html.ShouldNotContain("<script>alert(1)");
        using var jsonLd = Html.JsonLd(html);
        Html.Nodes(jsonLd, "Organization").ShouldHaveSingleItem().GetProperty("name").GetString().ShouldBe(EvilName);
    }

    [Fact]
    public async Task Get_JavascriptWebsite_IsNotLinked()
    {
        var html = await GetOkAsync("/providers/evil");
        using var jsonLd = Html.JsonLd(html);

        html.ShouldNotContain("href=\"javascript:");
        Html.Nodes(jsonLd, "Organization").Single().TryGetProperty("url", out _).ShouldBeFalse();
    }

    [Fact]
    public async Task Get_UnknownSlug_Returns404FriendlyHtml()
    {
        var response = await _factory.CreateClient().GetAsync(new Uri("/providers/no-such-provider", UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("text/html");
        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        html.ShouldContain("Page not found</h1>");
        Html.Robots(html).ShouldBe("noindex, follow");
        Html.Canonical(html).ShouldBeNull();
    }

    [Theory]
    [InlineData("/providers/Alpha-EOR")]
    [InlineData("/providers/bad_slug")]
    [InlineData("/providers/-alpha")]
    [InlineData("/providers/alpha--eor")]
    public async Task Get_BadFormatSlug_Returns404FriendlyHtml(string url)
    {
        var response = await _factory.CreateClient().GetAsync(new Uri(url, UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldContain("Page not found</h1>");
    }

    private async Task<string> GetOkAsync(string url)
    {
        var response = await _factory.CreateClient().GetAsync(new Uri(url, UriKind.Relative), TestContext.Current.CancellationToken);
        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, html);
        return html;
    }
}
