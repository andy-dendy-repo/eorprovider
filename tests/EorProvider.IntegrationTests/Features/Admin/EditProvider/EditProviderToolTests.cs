using System.Net;
using EorProvider.Api.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.Client;

namespace EorProvider.IntegrationTests.Features.Admin.EditProvider;

/// <summary>
/// Admin MCP tools <c>admin_get_provider</c>, <c>admin_create_provider</c> and <c>admin_update_provider</c> on
/// <c>/api/admin/mcp</c>: same handler and rules as the admin API. Seed: <see cref="SiteSeed"/>.
/// </summary>
public sealed class EditProviderToolTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new() { ImportApiKey = AdminClient.Key };
    private McpClient _client = null!;
    private int _alphaId;

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(SiteSeed.Providers);
        _alphaId = await AdminApiClient.IdAsync(_factory, "alpha-eor");
        _client = await Mcp.ConnectAdminAsync(_factory);
    }

    public async ValueTask DisposeAsync()
    {
        await _client.DisposeAsync();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task GetProvider_Existing_ReturnsCoreFields()
    {
        var body = Mcp.Structured(await Mcp.CallAsync(_client, "admin_get_provider", Args(_alphaId)));

        body.GetProperty("id").GetInt32().ShouldBe(_alphaId);
        body.GetProperty("name").GetString().ShouldBe("Alpha EOR");
        body.GetProperty("slug").GetString().ShouldBe("alpha-eor");
        body.GetProperty("basePriceUsd").GetInt32().ShouldBe(399);
        body.GetProperty("entityModel").GetString().ShouldBe("OwnedEntities");
        body.GetProperty("isVisible").GetBoolean().ShouldBeTrue();
    }

    [Fact]
    public async Task GetProvider_StoredDescription_ReturnsIt()
    {
        await _factory.QueryAsync(db => db.Providers.Where(p => p.Id == _alphaId).ExecuteUpdateAsync(s => s.SetProperty(p => p.Description, "One.\n\nTwo.")));

        var body = Mcp.Structured(await Mcp.CallAsync(_client, "admin_get_provider", Args(_alphaId)));

        body.GetProperty("description").GetString().ShouldBe("One.\n\nTwo.");
    }

    [Fact]
    public async Task GetProvider_Unknown_ReturnsNotFoundError() =>
        Mcp.Error(await Mcp.CallAsync(_client, "admin_get_provider", Args(999999)))
            .ShouldContain("No provider with id 999999. Find ids with admin_list_providers.", Case.Sensitive);

    [Fact]
    public async Task UpdateProvider_WithDescription_StoresNormalizedDescriptionAndReturnsIt()
    {
        var provider = Alpha();
        provider["description"] = "  First paragraph.  \r\n\r\n\r\n\r\nSecond paragraph.\r\n";

        var body = Mcp.Structured(await Mcp.CallAsync(_client, "admin_update_provider", Args(_alphaId, provider)));

        body.GetProperty("description").GetString().ShouldBe("First paragraph.\n\nSecond paragraph.");
        (await StoredAsync(p => p.Description)).ShouldBe("First paragraph.\n\nSecond paragraph.");
    }

    [Fact]
    public async Task UpdateProvider_Changed_GetReturnsTheNewValues()
    {
        var provider = Alpha();
        provider["website"] = "https://alpha.example/new";
        provider["basePriceUsd"] = 450;
        await Mcp.CallAsync(_client, "admin_update_provider", Args(_alphaId, provider));

        var body = Mcp.Structured(await Mcp.CallAsync(_client, "admin_get_provider", Args(_alphaId)));

        body.GetProperty("website").GetString().ShouldBe("https://alpha.example/new");
        body.GetProperty("basePriceUsd").GetInt32().ShouldBe(450);
    }

    [Fact]
    public async Task UpdateProvider_FieldsLeftOut_BecomeNull()
    {
        await _factory.QueryAsync(db => db.Providers.Where(p => p.Id == _alphaId).ExecuteUpdateAsync(s => s
            .SetProperty(p => p.Description, "Stored description.")
            .SetProperty(p => p.SortOrder, 7)));
        var provider = new Dictionary<string, object?> { ["name"] = "Alpha EOR", ["slug"] = "alpha-eor" };

        Mcp.Structured(await Mcp.CallAsync(_client, "admin_update_provider", Args(_alphaId, provider)));

        var alpha = await _factory.QueryAsync(db => db.Providers.AsNoTracking().SingleAsync(p => p.Id == _alphaId));
        alpha.Description.ShouldBeNull();
        alpha.Website.ShouldBeNull();
        alpha.BasePriceUsd.ShouldBeNull();
        alpha.SortOrder.ShouldBeNull();
        alpha.HeadquartersCountry.ShouldBeNull();
    }

    [Fact]
    public async Task UpdateProvider_Invalid_ReturnsFieldErrorsAndSavesNothing()
    {
        var provider = Alpha();
        provider["slug"] = "Bad Slug";
        provider["website"] = "ftp://alpha.example";

        var error = Mcp.Error(await Mcp.CallAsync(_client, "admin_update_provider", Args(_alphaId, provider)));

        error.ShouldContain("Invalid input, nothing was saved:", Case.Sensitive);
        error.ShouldContain("slug: Use lowercase letters and digits separated by single hyphens, e.g. acme-global.", Case.Sensitive);
        error.ShouldContain("website: Enter an absolute http:// or https:// URL.", Case.Sensitive);
        (await StoredAsync(p => p.Slug)).ShouldBe("alpha-eor");
    }

    [Fact]
    public async Task UpdateProvider_DescriptionOverMaxLength_ReturnsDescriptionError()
    {
        var provider = Alpha();
        provider["description"] = new string('a', FieldLengths.ProviderDescription + 1);

        var error = Mcp.Error(await Mcp.CallAsync(_client, "admin_update_provider", Args(_alphaId, provider)));

        error.ShouldContain("description: At most 2000 characters.", Case.Sensitive);
        (await StoredAsync(p => p.Description)).ShouldBeNull();
    }

    [Fact]
    public async Task UpdateProvider_DescriptionAtMaxLength_IsStored()
    {
        var provider = Alpha();
        provider["description"] = new string('a', FieldLengths.ProviderDescription);

        Mcp.Structured(await Mcp.CallAsync(_client, "admin_update_provider", Args(_alphaId, provider)));

        (await StoredAsync(p => p.Description)).ShouldNotBeNull().Length.ShouldBe(FieldLengths.ProviderDescription);
    }

    [Fact]
    public async Task UpdateProvider_Unknown_ReturnsNotFoundError() =>
        Mcp.Error(await Mcp.CallAsync(_client, "admin_update_provider", Args(999999, Alpha())))
            .ShouldContain("No provider with id 999999.", Case.Sensitive);

    [Fact]
    public async Task UpdateProvider_AfterProviderPageWasCached_PageShowsDescription()
    {
        var http = _factory.CreateClient();
        (await http.GetStringAsync(new Uri("/providers/alpha-eor", UriKind.Relative), TestContext.Current.CancellationToken))
            .ShouldNotContain("Written by the editors.");
        var provider = Alpha();
        provider["description"] = "Written by the editors.";

        Mcp.Structured(await Mcp.CallAsync(_client, "admin_update_provider", Args(_alphaId, provider)));

        (await http.GetStringAsync(new Uri("/providers/alpha-eor", UriKind.Relative), TestContext.Current.CancellationToken))
            .ShouldContain("Written by the editors.", Case.Sensitive);
    }

    [Fact]
    public async Task CreateProvider_Valid_ReturnsIdAndIsPublic()
    {
        var provider = new Dictionary<string, object?>
        {
            ["name"] = "Gamma EOR",
            ["slug"] = "gamma-eor",
            ["website"] = "https://gamma.example",
            ["description"] = "Gamma hires in Germany.",
        };

        var body = Mcp.Structured(await Mcp.CallAsync(_client, "admin_create_provider", new Dictionary<string, object?> { ["provider"] = provider }));

        var id = body.GetProperty("id").GetInt32();
        (await _factory.QueryAsync(db => db.Providers.Where(p => p.Id == id).Select(p => p.Description).SingleAsync())).ShouldBe("Gamma hires in Germany.");
        var response = await _factory.CreateClient().GetAsync(new Uri("/providers/gamma-eor", UriKind.Relative), TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task CreateProvider_DuplicateName_ReturnsNameErrorAndCreatesNothing()
    {
        var provider = new Dictionary<string, object?> { ["name"] = "alpha eor", ["slug"] = "alpha-two" };

        var error = Mcp.Error(await Mcp.CallAsync(_client, "admin_create_provider", new Dictionary<string, object?> { ["provider"] = provider }));

        error.ShouldContain("name: Another provider already has this name.", Case.Sensitive);
        (await _factory.QueryAsync(db => db.Providers.CountAsync())).ShouldBe(4);
    }

    private Task<T> StoredAsync<T>(System.Linq.Expressions.Expression<Func<Api.Domain.Provider, T>> field) =>
        _factory.QueryAsync(db => db.Providers.IgnoreQueryFilters().Where(p => p.Id == _alphaId).Select(field).SingleAsync());

    private static Dictionary<string, object?> Args(int providerId, Dictionary<string, object?>? provider = null)
    {
        var args = new Dictionary<string, object?> { ["providerId"] = providerId };
        if (provider is not null)
        {
            args["provider"] = provider;
        }

        return args;
    }

    /// <summary>Alpha's stored core fields (<see cref="SiteSeed"/>), as admin_get_provider returns them.</summary>
    private static Dictionary<string, object?> Alpha() => new()
    {
        ["name"] = "Alpha EOR",
        ["slug"] = "alpha-eor",
        ["website"] = "https://alpha.example",
        ["basePriceUsd"] = 399,
        ["countriesCovered"] = 100,
        ["foundedYear"] = 2012,
        ["headquartersCountry"] = "US",
        ["entityModel"] = "OwnedEntities",
    };
}
