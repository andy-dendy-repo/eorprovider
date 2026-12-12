using System.Net;
using System.Text.RegularExpressions;
using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;

namespace EorProvider.IntegrationTests.Features.Providers;

/// <summary>
/// The provider page at <c>/providers/{slug}</c>. Seed: <see cref="SiteSeed"/>, a provider whose name contains a script tag,
/// and Gamma (gamma-eor) with three services (inserted out of display order), an alias, a global price, one price shared by three countries, a single-country price,
/// a term, a rating and a directory listing, all with source URLs.
/// </summary>
public sealed partial class ProviderPageTests : IAsyncLifetime
{
    private const string EvilName = "Evil </script><script>alert(1)</script>";

    private static readonly string[] GammaSourceUrls =
    [
        "https://gamma.example/pricing-global",
        "https://gamma.example/pricing-eu",
        "https://gamma.example/pricing-it",
        "https://gamma.example/terms",
        "https://g2.example/gamma",
        "https://besteor.example/gamma",
    ];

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
            var gamma = new Provider
            {
                Name = "Gamma EOR",
                Slug = "gamma-eor",
                Website = "https://gamma.example",
                BasePriceUsd = 499,
                CountriesCovered = 40,
                Services =
                [
                    new() { ServiceId = ServiceSeed.Id("visa-immigration") },
                    new() { ServiceId = ServiceSeed.Id("employer-of-record") },
                    new() { ServiceId = ServiceSeed.Id("global-payroll") },
                ],
                UpdatedAt = SiteSeed.BetaUpdated,
                Aliases = [new ProviderAlias { Alias = "gamma people" }],
                Prices =
                [
                    GammaPrice(null, "Core", 49900, GammaSourceUrls[0], new DateOnly(2026, 9, 1)),
                    GammaPrice("DE", "Core", 79900, GammaSourceUrls[1], new DateOnly(2026, 11, 5)),
                    GammaPrice("FR", "Growth", 79900, GammaSourceUrls[1], new DateOnly(2026, 10, 2)),
                    GammaPrice("ES", null, 79900, GammaSourceUrls[1], new DateOnly(2026, 10, 2)),
                    GammaPrice("IT", "Core", 89900, GammaSourceUrls[2], new DateOnly(2026, 10, 2)),
                ],
                Terms = [new ProviderTerm { Kind = TermKind.Deposit, Status = TermStatus.None, SourceUrl = GammaSourceUrls[3], VerifiedOn = new DateOnly(2026, 10, 3) }],
                Ratings = [new ProviderRating { Platform = RatingPlatform.G2, Score = 4.5m, ReviewCount = 120, SourceUrl = GammaSourceUrls[4], VerifiedOn = new DateOnly(2026, 10, 4) }],
            };
            db.Providers.Add(gamma);
            var source = new Source { Key = "besteor", Name = "Best EOR", BaseUrl = "https://besteor.example" };
            db.Sources.Add(source);
            db.SourceItems.Add(new SourceItem { Source = source, Provider = gamma, Url = GammaSourceUrls[5], ContentHash = new string('a', 64) });
        });
    }

    private static ProviderPrice GammaPrice(string? country, string? plan, long amount, string sourceUrl, DateOnly verifiedOn) => new()
    {
        Service = ServiceKind.Eor,
        Plan = plan,
        CountryCode = country,
        Status = PriceStatus.Published,
        AmountMinor = amount,
        Currency = "USD",
        AmountUsdMinor = amount,
        Period = PricePeriod.PerEmployeeMonth,
        Billing = BillingCycle.Monthly,
        SourceUrl = sourceUrl,
        VerifiedOn = verifiedOn,
    };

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

        Html.Nodes(jsonLd, "Organization").ShouldHaveSingleItem().GetProperty("url").GetString().ShouldBe("https://alpha.example");
        var offer = Html.Nodes(jsonLd, "Service").ShouldHaveSingleItem().GetProperty("offers");
        offer.GetProperty("price").GetInt32().ShouldBe(399);
        var spec = offer.GetProperty("priceSpecification");
        spec.GetProperty("price").GetInt32().ShouldBe(399);
        spec.GetProperty("priceCurrency").GetString().ShouldBe("USD");
        Html.Nodes(jsonLd, "BreadcrumbList").ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Get_ProviderWithAlias_JsonLdOrganizationHasNoAlternateName()
    {
        using var jsonLd = Html.JsonLd(await GetOkAsync("/providers/alpha-eor"));

        Html.Nodes(jsonLd, "Organization").ShouldHaveSingleItem().TryGetProperty("alternateName", out _).ShouldBeFalse();
    }

    [Fact]
    public async Task Get_PricedProvider_JsonLdOfferHasNoUrl()
    {
        using var jsonLd = Html.JsonLd(await GetOkAsync("/providers/alpha-eor"));

        Html.Nodes(jsonLd, "Service").ShouldHaveSingleItem().GetProperty("offers").TryGetProperty("url", out _).ShouldBeFalse();
    }

    // ---- cleanup (issue #17) ----

    [Fact]
    public async Task Get_ProviderWithAlias_ShowsNoAliases()
    {
        var html = await GetOkAsync("/providers/gamma-eor");

        html.ShouldNotContain("Also known as");
        html.ShouldNotContain("gamma people");
    }

    [Fact]
    public async Task Get_PricedProvider_PricingHasServiceCountriesPriceBillingColumnsOnly()
    {
        var pricing = Section(await GetOkAsync("/providers/gamma-eor"), "pricing");

        HeaderCells().Matches(pricing).Select(m => m.Groups[1].Value).ShouldBe(["Service", "Countries", "Price", "Billing"]);
    }

    [Fact]
    public async Task Get_ProviderWithTermsAndRatings_TablesHaveCheckedButNoSourceColumn()
    {
        var html = await GetOkAsync("/providers/gamma-eor");

        HeaderCells().Matches(Section(html, "terms")).Select(m => m.Groups[1].Value).ShouldBe(["Term", "Status", "Details", "Checked"]);
        HeaderCells().Matches(Section(html, "ratings")).Select(m => m.Groups[1].Value).ShouldBe(["Platform", "Score", "Reviews", "Checked"]);
    }

    [Fact]
    public async Task Get_SamePriceInThreeCountries_RendersOneGroupedRow()
    {
        var pricing = Section(await GetOkAsync("/providers/gamma-eor"), "pricing");

        pricing.ShouldContain("<summary>3 countries</summary>");
        pricing.ShouldContain("France, Germany, Spain");
        Regex.Count(pricing, "<tr[ >]").ShouldBe(4); // header, global, three-country group, Italy
    }

    [Fact]
    public async Task Get_GlobalAndSingleCountryPrices_RenderGlobalAndCountryName()
    {
        var pricing = Section(await GetOkAsync("/providers/gamma-eor"), "pricing");

        Regex.IsMatch(pricing, @"<td[^>]*>\s*Global\s*</td>").ShouldBeTrue();
        Regex.IsMatch(pricing, @"<td[^>]*>\s*Italy\s*</td>").ShouldBeTrue();
    }

    [Fact]
    public async Task Get_ProviderWithSources_HasNoSourcesSectionOrSourceUrls()
    {
        var html = await GetOkAsync("/providers/gamma-eor");

        html.ShouldNotContain("id=\"sources\"");
        html.ShouldNotContain(">Source</a>");
        GammaSourceUrls.ShouldAllBe(url => !html.Contains(url, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Get_ProviderWithBasePriceSource_HasNoBasePriceSourceUrl() =>
        (await GetOkAsync("/providers/alpha-eor")).ShouldNotContain("https://alpha.example/pricing");

    [Fact]
    public async Task Get_CheckedFacts_ShowsLatestCheckDate() =>
        (await GetOkAsync("/providers/gamma-eor")).ShouldContain("<p>Data checked <time datetime=\"2026-11-05\">5 Nov 2026</time>.</p>");

    [Fact]
    public async Task Get_Provider_LinksDataCorrectionFormForThatProvider() =>
        (await GetOkAsync("/providers/beta-eor")).ShouldContain(
            "<a href=\"/contact?topic=data-correction&amp;provider=beta-eor\">Tell us</a>", Case.Sensitive);

    [Fact]
    public async Task Get_NoCheckedFacts_ShowsLastUpdateAsCheckDate() =>
        (await GetOkAsync("/providers/beta-eor")).ShouldContain("<p>Data checked <time datetime=\"2026-11-20\">20 Nov 2026</time>.</p>");

    // ---- header: website button and check date (issue #44) ----

    [Fact]
    public async Task Get_Provider_HasNoAtAGlanceBlock()
    {
        var html = await GetOkAsync("/providers/gamma-eor");

        html.ShouldNotContain("At a glance");
        html.ShouldNotContain("id=\"glance\"");
    }

    [Fact]
    public async Task Get_ProviderWithWebsite_LinksWebsiteOnceAsButtonWithHost()
    {
        var html = await GetOkAsync("/providers/gamma-eor");

        Regex.Count(html, "href=\"https://gamma.example\"").ShouldBe(1);
        html.ShouldContain(
            "<a class=\"btn btn-primary\" href=\"https://gamma.example\" rel=\"noopener\" data-ga-event=\"provider_website_click\" data-ga-provider=\"gamma-eor\">Visit Gamma EOR website</a>",
            Case.Sensitive);
        html.ShouldContain("<span class=\"text-body-secondary\">gamma.example</span>", Case.Sensitive);
    }

    [Fact]
    public async Task Get_ProviderWithWebsite_WebsiteLinkIsNotNofollow()
    {
        var anchor = WebsiteAnchor().Match(await GetOkAsync("/providers/gamma-eor"));

        anchor.Success.ShouldBeTrue("no website link");
        anchor.Value.ShouldNotContain("nofollow");
    }

    [Theory]
    [InlineData("/providers/thin-co")]
    [InlineData("/providers/evil")]
    public async Task Get_ProviderWithoutHttpWebsite_HasNoWebsiteButton(string url)
    {
        var html = await GetOkAsync(url);

        html.ShouldNotContain("provider-cta");
        html.ShouldNotContain("website</a>");
        html.ShouldNotContain("Not published", Case.Sensitive);
    }

    [Fact]
    public async Task Get_ProviderWithWebsite_JsonLdOrganizationKeepsUrl()
    {
        using var jsonLd = Html.JsonLd(await GetOkAsync("/providers/gamma-eor"));

        Html.Nodes(jsonLd, "Organization").ShouldHaveSingleItem().GetProperty("url").GetString().ShouldBe("https://gamma.example");
    }

    [GeneratedRegex("<a [^>]*data-ga-event=\"provider_website_click\"[^>]*>")]
    private static partial Regex WebsiteAnchor();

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

    /// <summary>The HTML from the section headed by <c>id="{id}"</c> up to the next section.</summary>
    private static string Section(string html, string id)
    {
        var start = html.IndexOf($"id=\"{id}\"", StringComparison.Ordinal);
        start.ShouldBeGreaterThanOrEqualTo(0, $"no section {id}");
        var end = html.IndexOf("</section>", start, StringComparison.Ordinal);
        return html[start..end];
    }

    [GeneratedRegex("<th scope=\"col\"[^>]*>([^<]*)</th>")]
    private static partial Regex HeaderCells();

    private async Task<string> GetOkAsync(string url)
    {
        var response = await _factory.CreateClient().GetAsync(new Uri(url, UriKind.Relative), TestContext.Current.CancellationToken);
        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, html);
        return html;
    }
}
