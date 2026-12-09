using EorProvider.Api.Domain;
using EorProvider.Api.Features.Seo.LlmsTxt;
using EorProvider.Api.Infrastructure.Web;

namespace EorProvider.UnitTests.Features.Seo;

public sealed class LlmsTxtEndpointTests
{
    private static readonly SiteSettings Site = new("https://eorprovider.com");
    private static readonly SiteStats Stats = new(2, 1, 599, 599, 599, new DateOnly(2026, 12, 8));
    private static readonly SiteStats NoStats = new(0, 0, null, null, null, null);

    private static readonly LlmsProvider Deel = new("deel", "Deel", 599, 150, EntityModel.OwnedEntities);
    private static readonly LlmsProvider Thin = new("acme", "Acme", null, 1, EntityModel.Unknown);

    [Fact]
    public void Build_Always_StartsWithSiteNameHeading() =>
        LlmsTxtEndpoint.Build(Site, NoStats, []).ShouldStartWith("# EOR Provider\n\n> Neutral comparison of Employer of Record");

    [Fact]
    public void Build_Stats_SummaryHasCountMedianAndDate() =>
        LlmsTxtEndpoint.Build(Site, Stats, [Deel]).ShouldContain(
            "> Neutral comparison of 2 Employer of Record (EOR) providers on published price, country coverage and entity model. " +
            "Median published EOR price: $599 per employee per month. Data checked 2026-12-08.\n");

    [Fact]
    public void Build_Always_ListsKeyPagesWithAbsoluteUrls()
    {
        var text = LlmsTxtEndpoint.Build(Site, NoStats, []);

        text.ShouldContain("- [All EOR providers compared](https://eorprovider.com/)");
        text.ShouldContain("- [About and contact](https://eorprovider.com/about)");
        text.ShouldContain("- [JSON API](https://eorprovider.com/api/providers)");
    }

    [Fact]
    public void Build_Always_ListsDevelopersPageWithMcpUrl() =>
        LlmsTxtEndpoint.Build(Site, NoStats, []).ShouldContain(
            "- [API and MCP server](https://eorprovider.com/developers): public read-only MCP server at https://eorprovider.com/mcp");

    [Fact]
    public void Build_Provider_LineHasPriceCountriesAndModel() =>
        LlmsTxtEndpoint.Build(Site, Stats, [Deel]).ShouldContain(
            "- [Deel](https://eorprovider.com/providers/deel): EOR from $599/employee/month, 150 countries, entity model: Owned entities\n");

    [Fact]
    public void Build_ProviderWithoutPriceOrModel_SaysNotPublishedAndSingularCountry() =>
        LlmsTxtEndpoint.Build(Site, Stats, [Thin]).ShouldContain(
            "- [Acme](https://eorprovider.com/providers/acme): EOR price not published, 1 country\n");

    [Fact]
    public void Build_Providers_CitationExampleUsesFirstProvider() =>
        LlmsTxtEndpoint.Build(Site, Stats, [Deel, Thin]).ShouldContain("for example https://eorprovider.com/providers/deel.");

    [Fact]
    public void Build_NoProviders_HasNoProvidersSection()
    {
        var text = LlmsTxtEndpoint.Build(Site, NoStats, []);

        text.ShouldNotContain("## Providers");
        text.ShouldNotContain("for example");
    }
}
