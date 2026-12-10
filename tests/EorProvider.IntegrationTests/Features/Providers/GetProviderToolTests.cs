using System.Net.Http.Json;
using System.Text.Json;
using EorProvider.Api.Domain;
using ModelContextProtocol.Client;

namespace EorProvider.IntegrationTests.Features.Providers;

/// <summary>MCP tool <c>get_eor_provider</c> over /mcp. Seed: <see cref="SiteSeed"/>.</summary>
public sealed class GetProviderToolTests : IAsyncLifetime
{
    private const string Get = "get_eor_provider";

    private readonly ApiFactory _factory = new();
    private McpClient _client = null!;

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(SiteSeed.Providers);
        _client = await Mcp.ConnectAsync(_factory);
    }

    public async ValueTask DisposeAsync()
    {
        await _client.DisposeAsync();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task Get_KnownSlug_ReturnsPageUrl()
    {
        var result = Mcp.Structured(await CallAsync("alpha-eor"));

        result.GetProperty("pageUrl").GetString().ShouldBe("https://eorprovider.com/providers/alpha-eor");
    }

    [Fact]
    public async Task Get_KnownSlug_ProviderHasFacts()
    {
        var provider = Mcp.Structured(await CallAsync("alpha-eor")).GetProperty("provider");

        provider.GetProperty("slug").GetString().ShouldBe("alpha-eor");
        provider.GetProperty("name").GetString().ShouldBe("Alpha EOR");
        provider.GetProperty("basePriceUsd").GetInt32().ShouldBe(399);
        provider.GetProperty("basePriceSourceUrl").GetString().ShouldBe("https://alpha.example/pricing");
    }

    [Fact]
    public async Task Get_KnownSlug_ProviderMatchesJsonApi()
    {
        using var api = JsonDocument.Parse(await _factory.CreateClient()
            .GetStringAsync(new Uri("/api/providers/alpha-eor", UriKind.Relative), TestContext.Current.CancellationToken));

        var provider = Mcp.Structured(await CallAsync("alpha-eor")).GetProperty("provider");

        JsonElement.DeepEquals(provider, api.RootElement).ShouldBeTrue(
            $"MCP provider differs from the JSON API:\n{provider}\n---\n{api.RootElement}");
    }

    [Fact]
    public async Task Get_ProviderWithDirectoryListing_HasNoSources()
    {
        await _factory.SeedAsync(db =>
        {
            var source = new Source { Key = "besteor", Name = "Best EOR", BaseUrl = "https://besteor.example" };
            db.SourceItems.Add(new SourceItem
            {
                Source = source,
                ProviderId = db.Providers.Single(p => p.Slug == "alpha-eor").Id,
                Url = "https://besteor.example/alpha",
                ContentHash = new string('a', 64),
            });
        });

        var result = Mcp.Structured(await CallAsync("alpha-eor"));

        result.GetProperty("provider").EnumerateObject().Select(p => p.Name).ShouldNotContain("sources");
        result.ToString().ShouldNotContain("besteor.example", Case.Sensitive);
    }

    [Theory]
    [InlineData(" Alpha-EOR ")]
    [InlineData("ALPHA-EOR")]
    public async Task Get_SlugWithCaseOrSpaces_IsNormalized(string slug) =>
        Mcp.Structured(await CallAsync(slug)).GetProperty("pageUrl").GetString().ShouldBe("https://eorprovider.com/providers/alpha-eor");

    [Fact]
    public async Task Get_UnknownSlug_ErrorPointsToSearch()
    {
        var error = Mcp.Error(await CallAsync("no-such-provider"));

        error.ShouldContain("No provider with slug 'no-such-provider'", Case.Sensitive);
        error.ShouldContain("search_eor_providers", Case.Sensitive);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("alpha_eor")]
    [InlineData("alpha eor")]
    [InlineData("-alpha")]
    [InlineData("alpha--eor")]
    [InlineData("../admin")]
    [InlineData("https://eorprovider.com/providers/alpha-eor")]
    public async Task Get_MalformedSlug_ErrorDescribesFormat(string slug)
    {
        var error = Mcp.Error(await CallAsync(slug));

        error.ShouldContain("slug: use lower-case letters, digits and hyphens", Case.Sensitive);
        error.ShouldContain("search_eor_providers", Case.Sensitive);
    }

    [Fact]
    public async Task Get_SlugOverMaxLength_IsError() =>
        Mcp.Error(await CallAsync(new string('a', Api.Features.Providers.GetProvider.GetProviderTool.MaxSlugLength + 1)))
            .ShouldContain("slug: ", Case.Sensitive);

    [Fact]
    public async Task Get_NoSlugArgument_IsError()
    {
        var result = await Mcp.CallAsync(_client, Get);

        (result.IsError ?? false).ShouldBeTrue();
    }

    private Task<ModelContextProtocol.Protocol.CallToolResult> CallAsync(string slug) =>
        Mcp.CallAsync(_client, Get, new Dictionary<string, object?> { ["slug"] = slug });
}
