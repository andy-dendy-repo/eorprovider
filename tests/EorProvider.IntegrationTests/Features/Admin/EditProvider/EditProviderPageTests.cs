using System.Net;
using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.IntegrationTests.Features.Admin.EditProvider;

/// <summary>
/// <c>/{Admin:Path}/providers/new</c> and <c>/{Admin:Path}/providers/{id}</c>: create and edit core fields, validation (400 with
/// the form), 404 for bad ids, and immediate eviction of the cached public pages. Seed: <see cref="SiteSeed"/>.
/// </summary>
public sealed class EditProviderPageTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new() { AdminPath = AdminClient.Path, ImportApiKey = AdminClient.Key };
    private AdminClient _admin = null!;
    private int _alphaId;

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(SiteSeed.Providers);
        _alphaId = await _factory.QueryAsync(db => db.Providers.Where(p => p.Slug == "alpha-eor").Select(p => p.Id).SingleAsync());
        _admin = await new AdminClient(_factory).SignedInAsync();
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    // ---- create ----

    [Fact]
    public async Task Get_New_RendersEmptyFormWithCountries()
    {
        var html = await _admin.ReadAsync(_admin.Url("providers/new"));

        html.ShouldContain("Create provider");
        html.ShouldContain("<option value=\"DE\">Germany</option>", Case.Sensitive);
    }

    [Fact]
    public async Task Post_New_CreatesProviderAndRedirectsWithSavedNotice()
    {
        var response = await PostAsync("providers/new", Gamma());

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        AdminClient.Location(response).ShouldBe(_admin.Url() + "?saved=gamma-eor");
        var gamma = await _factory.QueryAsync(db => db.Providers.AsNoTracking().SingleAsync(p => p.Slug == "gamma-eor"));
        gamma.Name.ShouldBe("Gamma EOR");
        gamma.Website.ShouldBe("https://gamma.example");
        gamma.BasePriceUsd.ShouldBe(450);
        gamma.CountriesCovered.ShouldBe(80);
        gamma.FoundedYear.ShouldBe(2019);
        gamma.HeadquartersCountry.ShouldBe("DE");
        gamma.EntityModel.ShouldBe(EntityModel.Hybrid);
        gamma.IsVisible.ShouldBeTrue();
        gamma.OwnedEntities.ShouldBe(12);
        gamma.UpdatedAt.ShouldBeGreaterThan(DateTimeOffset.UtcNow.AddMinutes(-5));
    }

    [Fact]
    public async Task Post_NewWithSurroundingWhitespaceAndUppercase_IsNormalized()
    {
        var response = await PostAsync("providers/new", Gamma(name: "  Gamma EOR ", slug: " Gamma-EOR ", country: "de"));

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        var gamma = await _factory.QueryAsync(db => db.Providers.AsNoTracking().SingleAsync(p => p.Slug == "gamma-eor"));
        gamma.Name.ShouldBe("Gamma EOR");
        gamma.HeadquartersCountry.ShouldBe("DE");
    }

    [Fact]
    public async Task Post_NewOptionalFieldsEmpty_StoresNulls()
    {
        var response = await PostAsync("providers/new",
        [
            new("Input.Name", "Minimal Co"), new("Input.Slug", "minimal-co"), new("Input.Website", " "), new("Input.BasePriceUsd", ""),
            new("Input.CountriesCovered", ""), new("Input.FoundedYear", ""), new("Input.HeadquartersCountry", ""),
            new("Input.EntityModel", "Unknown"), new("Input.OwnedEntities", ""),
        ]);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        var minimal = await _factory.QueryAsync(db => db.Providers.AsNoTracking().SingleAsync(p => p.Slug == "minimal-co"));
        minimal.Website.ShouldBeNull();
        minimal.BasePriceUsd.ShouldBeNull();
        minimal.HeadquartersCountry.ShouldBeNull();
        (await _factory.QueryAsync(db => db.ProviderServices.CountAsync(ps => ps.ProviderId == minimal.Id))).ShouldBe(0);
    }

    [Fact]
    public async Task Post_NewAfterPublicPagesWereCached_ShowsProviderEverywhere()
    {
        var client = _factory.CreateClient();
        (await ReadPublicAsync(client, "/")).ShouldNotContain("Gamma EOR");
        (await ReadPublicAsync(client, "/sitemap.xml")).ShouldNotContain("/providers/gamma-eor");
        (await ReadPublicAsync(client, "/llms.txt")).ShouldNotContain("Gamma EOR");

        (await PostAsync("providers/new", Gamma())).StatusCode.ShouldBe(HttpStatusCode.Redirect);

        (await ReadPublicAsync(client, "/")).ShouldContain("Gamma EOR");
        (await ReadPublicAsync(client, "/sitemap.xml")).ShouldContain("/providers/gamma-eor");
        (await ReadPublicAsync(client, "/llms.txt")).ShouldContain("Gamma EOR");
        (await ReadPublicAsync(client, "/providers/gamma-eor")).ShouldContain("Gamma EOR");
    }

    // ---- edit ----

    [Fact]
    public async Task Get_Existing_RendersStoredValues()
    {
        var html = await _admin.ReadAsync(_admin.Url($"providers/{_alphaId}"));

        html.ShouldContain("value=\"Alpha EOR\"", Case.Sensitive);
        html.ShouldContain("value=\"alpha-eor\"", Case.Sensitive);
        html.ShouldContain("value=\"399\"", Case.Sensitive);
        html.ShouldContain("<option value=\"US\" selected=\"selected\">", Case.Sensitive);
        html.ShouldContain("<option value=\"OwnedEntities\" selected=\"selected\">", Case.Sensitive);
        html.ShouldNotContain("name=\"Input.Services\"", Case.Sensitive); // services moved to their own tab
        html.ShouldContain("Save changes");
        html.ShouldContain("href=\"/providers/alpha-eor\"", Case.Sensitive);
    }

    [Fact]
    public async Task Get_Existing_RendersTabBarWithCoreActive()
    {
        var html = await _admin.ReadAsync(_admin.Url($"providers/{_alphaId}"));

        foreach (var tab in new[] { "services", "prices", "countries", "terms", "ratings", "aliases" })
        {
            html.ShouldContain($"href=\"{_admin.Url($"providers/{_alphaId}/{tab}")}\"", Case.Sensitive);
        }

        html.ShouldContain($"aria-current=\"page\" href=\"{_admin.Url($"providers/{_alphaId}")}\"", Case.Sensitive);
        html.ShouldContain($"action=\"{_admin.Url($"providers/{_alphaId}/visibility")}\"", Case.Sensitive);
        html.ShouldContain(">Hide</button>", Case.Sensitive);
        html.ShouldNotContain(">Hidden</span>", Case.Sensitive);
    }

    [Fact]
    public async Task Get_ExistingHidden_ShowsHiddenBadgeAndShowButton()
    {
        await _factory.QueryAsync(db => db.Providers.Where(p => p.Id == _alphaId).ExecuteUpdateAsync(s => s.SetProperty(p => p.IsVisible, false)));

        var html = await _admin.ReadAsync(_admin.Url($"providers/{_alphaId}"));

        html.ShouldContain(">Hidden</span>", Case.Sensitive);
        html.ShouldContain(">Show</button>", Case.Sensitive);
    }

    [Fact]
    public async Task Post_Existing_UpdatesCoreFieldsAndKeepsChildFacts()
    {
        var response = await PostAsync($"providers/{_alphaId}", Gamma(name: "Alpha Renamed", slug: "alpha-renamed"));

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        AdminClient.Location(response).ShouldBe(_admin.Url() + "?saved=alpha-renamed");
        var alpha = await _factory.QueryAsync(db => db.Providers.AsNoTracking()
            .Include(p => p.Prices).Include(p => p.Aliases).Include(p => p.Terms).Include(p => p.Countries)
            .SingleAsync(p => p.Id == _alphaId));
        alpha.Name.ShouldBe("Alpha Renamed");
        alpha.Slug.ShouldBe("alpha-renamed");
        alpha.BasePriceUsd.ShouldBe(450);
        alpha.UpdatedAt.ShouldBeGreaterThan(SiteSeed.AlphaUpdated);
        alpha.Prices.Count.ShouldBe(1);
        alpha.Aliases.Count.ShouldBe(1);
        alpha.Terms.Count.ShouldBe(1);
        alpha.Countries.Count.ShouldBe(1);
        (await _factory.QueryAsync(db => db.Providers.CountAsync())).ShouldBe(4);
    }

    [Fact]
    public async Task Post_Existing_KeepsServices()
    {
        (await PostAsync($"providers/{_alphaId}", Gamma(name: "Alpha EOR", slug: "alpha-eor"))).StatusCode.ShouldBe(HttpStatusCode.Redirect);

        (await ServiceSlugsAsync(_alphaId)).ShouldBe(["employer-of-record"]); // services have their own tab
    }

    [Fact]
    public async Task Post_ExistingKeepsOwnNameAndSlug_IsNotADuplicate()
    {
        var response = await PostAsync($"providers/{_alphaId}", Gamma(name: "Alpha EOR", slug: "alpha-eor"));

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
    }

    [Fact]
    public async Task Post_ExistingAfterProviderPageWasCached_ShowsChangeImmediately()
    {
        var client = _factory.CreateClient();
        (await ReadPublicAsync(client, "/providers/alpha-eor")).ShouldNotContain("Alpha Prime");
        (await ReadPublicAsync(client, "/")).ShouldNotContain("Alpha Prime");

        (await PostAsync($"providers/{_alphaId}", Gamma(name: "Alpha Prime", slug: "alpha-eor"))).StatusCode.ShouldBe(HttpStatusCode.Redirect);

        (await ReadPublicAsync(client, "/providers/alpha-eor")).ShouldContain("Alpha Prime");
        (await ReadPublicAsync(client, "/")).ShouldContain("Alpha Prime");
    }

    [Fact]
    public async Task Post_ExistingSlugChanged_OldPublicUrlReturns404()
    {
        var client = _factory.CreateClient();
        await ReadPublicAsync(client, "/providers/alpha-eor");
        (await ReadPublicAsync(client, "/sitemap.xml")).ShouldContain("/providers/alpha-eor<");

        (await PostAsync($"providers/{_alphaId}", Gamma(name: "Alpha EOR", slug: "alpha-new"))).StatusCode.ShouldBe(HttpStatusCode.Redirect);

        (await client.GetAsync(new Uri("/providers/alpha-eor", UriKind.Relative), TestContext.Current.CancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var sitemap = await ReadPublicAsync(client, "/sitemap.xml");
        sitemap.ShouldNotContain("/providers/alpha-eor<");
        sitemap.ShouldContain("/providers/alpha-new<");
    }

    // ---- not found ----

    [Theory]
    [InlineData("providers/0")]
    [InlineData("providers/999999")]
    [InlineData("providers/abc")]
    [InlineData("providers/-1")]
    [InlineData("providers/NEW")]
    [InlineData("providers/99999999999")]
    public async Task Get_InvalidOrUnknownId_Returns404(string relative)
    {
        var response = await _admin.GetAsync(_admin.Url(relative));

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Post_UnknownId_Returns404AndCreatesNothing()
    {
        var response = await PostAsync("providers/999999", Gamma(), tokenPage: "providers/new");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await _factory.QueryAsync(db => db.Providers.CountAsync())).ShouldBe(4);
    }

    // ---- antiforgery ----

    [Fact]
    public async Task Post_WithoutAntiforgeryToken_Returns400AndCreatesNothing()
    {
        var response = await _admin.PostRawAsync(_admin.Url("providers/new"), Gamma());

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await _factory.QueryAsync(db => db.Providers.CountAsync())).ShouldBe(4);
    }

    [Fact]
    public async Task Post_AnonymousTokenAfterLogin_Returns400()
    {
        var client = new AdminClient(_factory);
        var anonymousToken = await client.TokenAsync(client.Url("login"));
        await client.SignedInAsync();

        var response = await client.PostRawAsync(client.Url("providers/new"), [.. Gamma(), new("__RequestVerificationToken", anonymousToken)]);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Post_Anonymous_RedirectsToLoginAndCreatesNothing()
    {
        var anonymous = new AdminClient(_factory);

        var response = await anonymous.PostRawAsync(anonymous.Url("providers/new"), Gamma());

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        AdminClient.Location(response).ShouldStartWith(anonymous.Url("login"), Case.Sensitive);
        (await _factory.QueryAsync(db => db.Providers.CountAsync())).ShouldBe(4);
    }

    // ---- validation ----

    [Theory]
    [InlineData("Alpha EOR", "Another provider already has this name.")]
    [InlineData("alpha eor", "Another provider already has this name.")]
    [InlineData("ALPHA EOR", "Another provider already has this name.")]
    [InlineData(" Alpha EOR ", "Another provider already has this name.")]
    [InlineData("", "Enter the provider name.")]
    public async Task Post_NewInvalidName_Returns400WithError(string name, string error) =>
        await AssertRejectedAsync(Gamma(name: name), error);

    [Theory]
    [InlineData("alpha-eor", "Another provider already uses this slug.")]
    [InlineData("Alpha-EOR", "Another provider already uses this slug.")]
    [InlineData("bad slug", "Use lowercase letters and digits")]
    [InlineData("bad--slug", "Use lowercase letters and digits")]
    [InlineData("-bad", "Use lowercase letters and digits")]
    [InlineData("bad-", "Use lowercase letters and digits")]
    [InlineData("bäd", "Use lowercase letters and digits")]
    [InlineData("bad/slug", "Use lowercase letters and digits")]
    [InlineData("", "Enter a slug.")]
    public async Task Post_NewInvalidSlug_Returns400WithError(string slug, string error) =>
        await AssertRejectedAsync(Gamma(slug: slug), error);

    [Theory]
    [InlineData("ftp://gamma.example")]
    [InlineData("javascript:alert(1)")]
    [InlineData("gamma.example")]
    [InlineData("/relative")]
    public async Task Post_NewNonHttpWebsite_Returns400WithError(string website) =>
        await AssertRejectedAsync(Gamma(website: website), "Enter an absolute http:// or https:// URL.");

    [Fact]
    public async Task Post_NewCountryNameInsteadOfCode_Returns400WithLengthError() =>
        await AssertRejectedAsync(Gamma(country: "Germany"), "At most 2 characters.");

    [Theory]
    [InlineData("ZZ")]
    [InlineData("D")]
    public async Task Post_NewUnknownCountry_Returns400WithError(string country) =>
        await AssertRejectedAsync(Gamma(country: country), "Choose a country from the list (ISO 3166-1 alpha-2 code).");

    [Theory]
    [InlineData("Input.BasePriceUsd", "-1", "Must be between 0 and 100000.")]
    [InlineData("Input.BasePriceUsd", "100001", "Must be between 0 and 100000.")]
    [InlineData("Input.CountriesCovered", "-1", "Must be between 0 and 300.")]
    [InlineData("Input.CountriesCovered", "301", "Must be between 0 and 300.")]
    [InlineData("Input.OwnedEntities", "-1", "Must be between 0 and 300.")]
    [InlineData("Input.OwnedEntities", "301", "Must be between 0 and 300.")]
    [InlineData("Input.FoundedYear", "1799", "Enter a year between 1800 and")]
    [InlineData("Input.SortOrder", "-1", "Must be between 0 and 10000.")]
    [InlineData("Input.SortOrder", "10001", "Must be between 0 and 10000.")]
    [InlineData("Input.BasePriceUsd", "abc", null)]
    [InlineData("Input.SortOrder", "first", null)]
    public async Task Post_NewNumberOutOfRange_Returns400(string field, string value, string? error)
    {
        var fields = Gamma().Where(f => f.Key != field).Append(new(field, value)).ToList();

        await AssertRejectedAsync(fields, error);
    }

    [Fact]
    public async Task Post_NewFoundedYearAfterNextYear_Returns400WithError()
    {
        var tooLate = (DateTimeOffset.UtcNow.Year + 2).ToString(System.Globalization.CultureInfo.InvariantCulture);
        var fields = Gamma().Where(f => f.Key != "Input.FoundedYear").Append(new("Input.FoundedYear", tooLate)).ToList();

        await AssertRejectedAsync(fields, "Enter a year between 1800 and");
    }

    [Theory]
    [InlineData("Input.EntityModel", "99")]
    [InlineData("Input.EntityModel", "Big")]
    public async Task Post_NewUnknownEnumValue_Returns400(string field, string value)
    {
        var fields = Gamma().Where(f => f.Key != field).Append(new(field, value)).ToList();

        await AssertRejectedAsync(fields, "Use one of: Unknown, OwnedEntities, Partner, Hybrid, Aggregator.");
    }

    [Fact]
    public async Task Post_NewNameTooLong_Returns400() =>
        await AssertRejectedAsync(Gamma(name: new string('a', 1000)), error: null);

    [Fact]
    public async Task Post_ExistingDuplicateSlug_Returns400AndKeepsStoredValues()
    {
        var response = await PostAsync($"providers/{_alphaId}", Gamma(name: "Alpha EOR", slug: "beta-eor"));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldContain("Another provider already uses this slug.");
        var slug = await _factory.QueryAsync(db => db.Providers.Where(p => p.Id == _alphaId).Select(p => p.Slug).SingleAsync());
        slug.ShouldBe("alpha-eor");
    }

    [Fact]
    public async Task Post_ExistingDuplicateNameDifferentCase_Returns400()
    {
        var response = await PostAsync($"providers/{_alphaId}", Gamma(name: "beta eor", slug: "alpha-eor"));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldContain("Another provider already has this name.");
    }

    [Fact]
    public async Task Post_NewInvalid_RerendersFormWithPostedValues()
    {
        var response = await PostAsync("providers/new", Gamma(name: "Unique Name", website: "ftp://gamma.example"));

        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        html.ShouldContain("Fix the errors below; nothing was saved.");
        html.ShouldContain("value=\"Unique Name\"", Case.Sensitive);
        html.ShouldContain("<option value=\"DE\" selected=\"selected\">Germany</option>", Case.Sensitive);
    }

    // ---- description ----

    [Fact]
    public async Task Get_ExistingWithDescription_RendersItInTextarea()
    {
        await _factory.QueryAsync(db => db.Providers.Where(p => p.Id == _alphaId)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Description, "One & two.\n\nThree.")));

        var html = await _admin.ReadAsync(_admin.Url($"providers/{_alphaId}"));

        var textarea = System.Text.RegularExpressions.Regex.Match(
            html, "<textarea[^>]*name=\"Input.Description\"[^>]*>(.*?)</textarea>", System.Text.RegularExpressions.RegexOptions.Singleline);
        textarea.Success.ShouldBeTrue();
        textarea.Value.ShouldContain("maxlength=\"2000\"", Case.Sensitive);
        System.Net.WebUtility.HtmlDecode(textarea.Groups[1].Value).Trim().ShouldBe("One & two.\n\nThree.");
    }

    [Fact]
    public async Task Post_ExistingDescription_SavesNormalizedText()
    {
        var fields = Gamma(name: "Alpha EOR", slug: "alpha-eor");
        fields.Add(new("Input.Description", "First.  \r\n\r\n\r\n\r\nSecond.\r\n"));

        var response = await PostAsync($"providers/{_alphaId}", fields);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        (await StoredDescriptionAsync()).ShouldBe("First.\n\nSecond.");
    }

    [Fact]
    public async Task Post_ExistingEmptyDescription_StoresNull()
    {
        await _factory.QueryAsync(db => db.Providers.Where(p => p.Id == _alphaId)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Description, "Old.")));
        var fields = Gamma(name: "Alpha EOR", slug: "alpha-eor");
        fields.Add(new("Input.Description", "  "));

        (await PostAsync($"providers/{_alphaId}", fields)).StatusCode.ShouldBe(HttpStatusCode.Redirect);

        (await StoredDescriptionAsync()).ShouldBeNull();
    }

    [Fact]
    public async Task Post_ExistingDescriptionOverMaxLength_Returns400AndKeepsStoredValue()
    {
        await _factory.QueryAsync(db => db.Providers.Where(p => p.Id == _alphaId)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Description, "Old.")));
        var fields = Gamma(name: "Alpha EOR", slug: "alpha-eor");
        fields.Add(new("Input.Description", new string('a', FieldLengths.ProviderDescription + 1)));

        var response = await PostAsync($"providers/{_alphaId}", fields);

        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        html.ShouldContain("At most 2000 characters.");
        (await StoredDescriptionAsync()).ShouldBe("Old.");
    }

    private Task<string?> StoredDescriptionAsync() =>
        _factory.QueryAsync(db => db.Providers.Where(p => p.Id == _alphaId).Select(p => p.Description).SingleAsync());

    // ---- sort order ----

    [Fact]
    public async Task Get_New_RendersEmptySortOrderNumberField()
    {
        var html = await _admin.ReadAsync(_admin.Url("providers/new"));

        var input = SortOrderInput(html);
        input.ShouldContain("type=\"number\"", Case.Sensitive);
        input.ShouldContain("min=\"0\"", Case.Sensitive);
        input.ShouldContain("max=\"10000\"", Case.Sensitive);
        input.ShouldContain("value=\"\"", Case.Sensitive);
        html.ShouldContain("<label class=\"form-label\" for=\"Input_SortOrder\">Sort order</label>", Case.Sensitive);
    }

    [Fact]
    public async Task Get_Existing_PrefillsSortOrder()
    {
        await _factory.QueryAsync(db => db.Providers.Where(p => p.Id == _alphaId).ExecuteUpdateAsync(s => s.SetProperty(p => p.SortOrder, 42)));

        var html = await _admin.ReadAsync(_admin.Url($"providers/{_alphaId}"));

        SortOrderInput(html).ShouldContain("value=\"42\"", Case.Sensitive);
    }

    [Fact]
    public async Task Post_NewWithSortOrder_StoresIt()
    {
        var response = await PostAsync("providers/new", [.. Gamma(), new("Input.SortOrder", "15")]);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        (await StoredSortOrderAsync("gamma-eor")).ShouldBe(15);
    }

    [Theory]
    [InlineData("0", 0)]
    [InlineData("10000", 10000)]
    [InlineData("", null)]
    public async Task Post_NewSortOrderAtBoundsOrEmpty_IsStored(string value, int? expected)
    {
        var response = await PostAsync("providers/new", [.. Gamma(), new("Input.SortOrder", value)]);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        (await StoredSortOrderAsync("gamma-eor")).ShouldBe(expected);
    }

    [Fact]
    public async Task Post_ExistingEmptySortOrder_ClearsIt()
    {
        await _factory.QueryAsync(db => db.Providers.Where(p => p.Id == _alphaId).ExecuteUpdateAsync(s => s.SetProperty(p => p.SortOrder, 42)));

        var response = await PostAsync($"providers/{_alphaId}", [.. Gamma(name: "Alpha EOR", slug: "alpha-eor"), new("Input.SortOrder", "")]);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        (await StoredSortOrderAsync("alpha-eor")).ShouldBeNull();
    }

    [Fact]
    public async Task Post_ExistingSortOrderOutOfRange_Returns400AndKeepsStoredValue()
    {
        await _factory.QueryAsync(db => db.Providers.Where(p => p.Id == _alphaId).ExecuteUpdateAsync(s => s.SetProperty(p => p.SortOrder, 42)));

        var response = await PostAsync($"providers/{_alphaId}", [.. Gamma(name: "Alpha EOR", slug: "alpha-eor"), new("Input.SortOrder", "10001")]);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldContain("Must be between 0 and 10000.");
        (await StoredSortOrderAsync("alpha-eor")).ShouldBe(42);
    }

    [Fact]
    public async Task Post_NewInvalid_RerendersPostedSortOrder()
    {
        var response = await PostAsync("providers/new", [.. Gamma(website: "ftp://gamma.example"), new("Input.SortOrder", "33")]);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        SortOrderInput(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldContain("value=\"33\"", Case.Sensitive);
    }

    private static string SortOrderInput(string html)
    {
        var match = System.Text.RegularExpressions.Regex.Match(html, "<input[^>]*name=\"Input.SortOrder\"[^>]*>");
        match.Success.ShouldBeTrue("form has no Input.SortOrder field");
        return match.Value;
    }

    private Task<int?> StoredSortOrderAsync(string slug) =>
        _factory.QueryAsync(db => db.Providers.IgnoreQueryFilters().Where(p => p.Slug == slug).Select(p => p.SortOrder).SingleAsync());

    private async Task AssertRejectedAsync(IEnumerable<KeyValuePair<string, string>> fields, string? error)
    {
        var response = await PostAsync("providers/new", fields);

        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, html);
        html.ShouldContain("Fix the errors below; nothing was saved.");
        if (error is not null)
        {
            System.Net.WebUtility.HtmlDecode(html).ShouldContain(error);
        }

        (await _factory.QueryAsync(db => db.Providers.CountAsync())).ShouldBe(4);
    }

    private Task<List<string>> ServiceSlugsAsync(int providerId) =>
        _factory.QueryAsync(db => db.ProviderServices.Where(ps => ps.ProviderId == providerId)
            .OrderBy(ps => ps.Service!.SortOrder).Select(ps => ps.Service!.Slug).ToListAsync());

    private Task<HttpResponseMessage> PostAsync(string relative, IEnumerable<KeyValuePair<string, string>> fields, string? tokenPage = null) =>
        _admin.PostFormAsync(_admin.Url(relative), fields, _admin.Url(tokenPage ?? relative));

    private static async Task<string> ReadPublicAsync(HttpClient client, string url)
    {
        var response = await client.GetAsync(new Uri(url, UriKind.Relative), TestContext.Current.CancellationToken);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, url);
        return body;
    }

    /// <summary>A valid, indexable provider form (Gamma EOR), with overrides.</summary>
    private static List<KeyValuePair<string, string>> Gamma(
        string name = "Gamma EOR", string slug = "gamma-eor", string website = "https://gamma.example", string country = "DE") =>
    [
        new("Input.Name", name),
        new("Input.Slug", slug),
        new("Input.Website", website),
        new("Input.BasePriceUsd", "450"),
        new("Input.CountriesCovered", "80"),
        new("Input.FoundedYear", "2019"),
        new("Input.HeadquartersCountry", country),
        new("Input.EntityModel", "Hybrid"),
        new("Input.OwnedEntities", "12"),
    ];
}
