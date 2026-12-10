using System.Net;
using System.Text.RegularExpressions;
using EorProvider.Api.Domain;
using EorProvider.Api.Features.Site.Contact;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.IntegrationTests.Features.Site;

/// <summary>
/// <c>/contact</c> (form, prefill, validation, honeypot, antiforgery, per-IP POST limit) and <c>/contact/thanks</c>.
/// Seed: <see cref="SiteSeed"/> plus a hidden provider (hidden-co). Each test has its own app, so rate-limit buckets never leak
/// between tests; requests still carry an explicit <c>CF-Connecting-IP</c> so the bucket is the one under test.
/// </summary>
public sealed partial class ContactPageTests : IAsyncLifetime
{
    private const string ClientIpHeader = "CF-Connecting-IP";
    private const string DefaultIp = "203.0.113.10";

    private readonly ApiFactory _factory = new();
    private int _alphaId;

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(db =>
        {
            SiteSeed.Providers(db);
            db.Providers.Add(new Provider { Name = "Hidden Co", Slug = "hidden-co", IsVisible = false });
        });
        _alphaId = await _factory.QueryAsync(db => db.Providers.Where(p => p.Slug == "alpha-eor").Select(p => p.Id).SingleAsync());
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    // ---- GET /contact ----

    [Fact]
    public async Task Get_Contact_Returns200WithOneH1CanonicalAndIndexable()
    {
        var html = await ReadAsync(NewClient(), "/contact");

        Html.H1Count(html).ShouldBe(1);
        Html.Canonical(html).ShouldBe("https://eorprovider.com/contact");
        Html.Robots(html).ShouldBe(PageMeta.IndexRobots);
    }

    [Fact]
    public async Task Get_Contact_JsonLdHasOrganizationAndContactPage()
    {
        using var jsonLd = Html.JsonLd(await ReadAsync(NewClient(), "/contact"));

        var page = Html.Nodes(jsonLd, "ContactPage").ShouldHaveSingleItem();
        page.GetProperty("url").GetString().ShouldBe("https://eorprovider.com/contact");
        page.GetProperty("about").GetProperty("@id").GetString().ShouldBe("https://eorprovider.com/#org");
        var org = Html.Nodes(jsonLd, "Organization").ShouldHaveSingleItem();
        org.GetProperty("@id").GetString().ShouldBe("https://eorprovider.com/#org");
        org.GetProperty("email").GetString().ShouldBe(SiteSettings.ContactEmail);
    }

    [Fact]
    public async Task Get_Contact_OffersEmailAlternative() =>
        (await ReadAsync(NewClient(), "/contact")).ShouldContain($"href=\"mailto:{SiteSettings.ContactEmail}\"", Case.Sensitive);

    [Fact]
    public async Task Get_Contact_HasHiddenHoneypotField()
    {
        var html = await ReadAsync(NewClient(), "/contact");

        html.ShouldContain(
            "<input id=\"website\" name=\"website\" type=\"text\" tabindex=\"-1\" autocomplete=\"off\">", Case.Sensitive);
        html.ShouldContain("<div class=\"contact-hp\" aria-hidden=\"true\">", Case.Sensitive);
    }

    [Fact]
    public async Task Get_Contact_ProviderListHasVisibleSluggedProvidersByName()
    {
        var html = await ReadAsync(NewClient(), "/contact");

        OptionValues(html, "Input_Provider").ShouldBe(["", "alpha-eor", "beta-eor", "thin-co"]); // no hidden-co, no slug-less Legacy
    }

    [Fact]
    public async Task Get_Contact_TopicListHasEveryTopic()
    {
        var html = await ReadAsync(NewClient(), "/contact");

        OptionValues(html, "Input_Topic").ShouldBe(["", "listing", "data-correction", "other"]);
    }

    [Fact]
    public async Task Get_Contact_NothingPreselected()
    {
        var html = await ReadAsync(NewClient(), "/contact");

        SelectedValue(html, "Input_Topic").ShouldBeNull();
        SelectedValue(html, "Input_Provider").ShouldBeNull();
    }

    [Theory]
    [InlineData("listing", "listing")]
    [InlineData("LISTING", "listing")]
    [InlineData("data-correction", "data-correction")]
    [InlineData("Other", "other")]
    public async Task Get_TopicQuery_PreselectsTopic(string topic, string expected)
    {
        var html = await ReadAsync(NewClient(), "/contact?topic=" + Uri.EscapeDataString(topic));

        SelectedValue(html, "Input_Topic").ShouldBe(expected);
    }

    [Theory]
    [InlineData("eor")]
    [InlineData("ListingInquiry")]
    [InlineData("")]
    public async Task Get_UnknownTopicQuery_PreselectsNothing(string topic)
    {
        var html = await ReadAsync(NewClient(), "/contact?topic=" + Uri.EscapeDataString(topic));

        SelectedValue(html, "Input_Topic").ShouldBeNull();
    }

    [Theory]
    [InlineData("alpha-eor")]
    [InlineData("ALPHA-EOR")]
    public async Task Get_ProviderQuery_PreselectsProvider(string provider)
    {
        var html = await ReadAsync(NewClient(), "/contact?topic=data-correction&provider=" + Uri.EscapeDataString(provider));

        SelectedValue(html, "Input_Provider").ShouldBe("alpha-eor");
        SelectedValue(html, "Input_Topic").ShouldBe("data-correction");
    }

    [Theory]
    [InlineData("no-such-provider")]
    [InlineData("hidden-co")]
    public async Task Get_UnknownOrHiddenProviderQuery_PreselectsNothing(string provider)
    {
        var response = await NewClient().GetAsync(new Uri("/contact?provider=" + provider, UriKind.Relative), TestContext.Current.CancellationToken);
        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        SelectedValue(html, "Input_Provider").ShouldBeNull();
        html.ShouldNotContain("Hidden Co");
    }

    // ---- POST /contact: success ----

    [Fact]
    public async Task Post_Valid_Redirects303ToThanks()
    {
        var response = await PostAsync(NewClient(), Valid());

        response.StatusCode.ShouldBe(HttpStatusCode.SeeOther);
        response.Headers.Location!.OriginalString.ShouldBe("/contact/thanks");
    }

    [Fact]
    public async Task Post_Valid_SavesTrimmedMessageWithProvider()
    {
        var before = DateTime.UtcNow.AddSeconds(-1);

        await PostAsync(NewClient(), Valid(
            ("Input.Name", "  Ann Lee  "),
            ("Input.Email", " ann@acme.example "),
            ("Input.Company", "  Acme  "),
            ("Input.Topic", " data-correction "),
            ("Input.Provider", " alpha-eor "),
            ("Input.Message", "  The price is $499 now, see the pricing page.  ")));

        var saved = await _factory.QueryAsync(db => db.ContactMessages.AsNoTracking().SingleAsync());
        saved.Name.ShouldBe("Ann Lee");
        saved.Email.ShouldBe("ann@acme.example");
        saved.Company.ShouldBe("Acme");
        saved.Topic.ShouldBe(ContactTopic.DataCorrection);
        saved.ProviderId.ShouldBe(_alphaId);
        saved.Message.ShouldBe("The price is $499 now, see the pricing page.");
        saved.CreatedAt.ShouldBeInRange(before, DateTime.UtcNow.AddSeconds(1));
    }

    [Fact]
    public async Task Post_ProviderSlugInOtherCase_LinksProvider()
    {
        await PostAsync(NewClient(), Valid(("Input.Provider", "Alpha-EOR")));

        (await _factory.QueryAsync(db => db.ContactMessages.Select(m => m.ProviderId).SingleAsync())).ShouldBe(_alphaId);
    }

    [Fact]
    public async Task Post_BlankOptionalFields_SavesNulls()
    {
        var response = await PostAsync(NewClient(), Valid(("Input.Company", "   "), ("Input.Provider", "")));

        response.StatusCode.ShouldBe(HttpStatusCode.SeeOther);
        var saved = await _factory.QueryAsync(db => db.ContactMessages.AsNoTracking().SingleAsync());
        saved.Company.ShouldBeNull();
        saved.ProviderId.ShouldBeNull();
    }

    [Theory]
    [InlineData("listing", ContactTopic.ListingInquiry)]
    [InlineData("data-correction", ContactTopic.DataCorrection)]
    [InlineData("OTHER", ContactTopic.Other)]
    public async Task Post_Topic_StoresMatchingTopic(string topic, ContactTopic expected)
    {
        await PostAsync(NewClient(), Valid(("Input.Topic", topic)));

        (await _factory.QueryAsync(db => db.ContactMessages.Select(m => m.Topic).SingleAsync())).ShouldBe(expected);
    }

    [Fact]
    public async Task Post_MessageAtMinimumLengthAfterTrim_IsSaved()
    {
        var response = await PostAsync(NewClient(), Valid(("Input.Message", "   " + new string('a', ContactInput.MessageMinLength) + "   ")));

        response.StatusCode.ShouldBe(HttpStatusCode.SeeOther);
        (await _factory.QueryAsync(db => db.ContactMessages.CountAsync())).ShouldBe(1);
    }

    [Fact]
    public async Task Post_FieldsAtMaximumLength_AreSaved()
    {
        var response = await PostAsync(NewClient(), Valid(
            ("Input.Name", new string('n', FieldLengths.Name)),
            ("Input.Company", new string('c', FieldLengths.Company)),
            ("Input.Message", new string('m', FieldLengths.ContactMessage))));

        response.StatusCode.ShouldBe(HttpStatusCode.SeeOther);
        (await _factory.QueryAsync(db => db.ContactMessages.CountAsync())).ShouldBe(1);
    }

    // ---- POST /contact: rejected ----

    public static TheoryData<string, string, string> InvalidFields() => new()
    {
        { "Name", "", "Enter your name." },
        { "Name", "    ", "Enter your name." },
        { "Name", new string('n', FieldLengths.Name + 1), "Use at most 200 characters." },
        { "Email", "", "Enter your email address." },
        { "Email", "not-an-email", "Enter a valid email address, e.g. name@company.com." },
        { "Email", new string('e', FieldLengths.Email) + "@x.example", "Use at most 254 characters." },
        { "Email", "ann@acme.example?subject=Hi&body=Text", "Enter a valid email address, e.g. name@company.com." },
        { "Email", "ann lee@acme.example", "Enter a valid email address, e.g. name@company.com." },
        { "Company", new string('c', FieldLengths.Company + 1), "Use at most 200 characters." },
        { "Topic", "", "Choose a topic." },
        { "Topic", "eor", "Choose a topic from the list." },
        { "Provider", "no-such-provider", "Choose a provider from the list." },
        { "Provider", "hidden-co", "Choose a provider from the list." },
        { "Message", "", "Enter your message." },
        { "Message", "  too short  ", "Write between 10 and 5000 characters." },
        { "Message", new string('m', FieldLengths.ContactMessage + 1), "Write between 10 and 5000 characters." },
    };

    [Theory]
    [MemberData(nameof(InvalidFields))]
    public async Task Post_InvalidField_Returns400WithFieldErrorAndSavesNothing(string field, string value, string error)
    {
        var response = await PostAsync(NewClient(), Valid(($"Input.{field}", value)));
        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        FieldError(html, field).ShouldBe(error);
        html.ShouldContain("your message was not sent");
        (await _factory.QueryAsync(db => db.ContactMessages.CountAsync())).ShouldBe(0);
    }

    [Fact]
    public async Task Post_InvalidField_OnlyThatFieldHasAnError()
    {
        var html = await (await PostAsync(NewClient(), Valid(("Input.Email", "not-an-email")))).Content
            .ReadAsStringAsync(TestContext.Current.CancellationToken);

        foreach (var field in new[] { "Name", "Company", "Topic", "Provider", "Message" })
        {
            FieldError(html, field).ShouldBeNull(field);
        }
    }

    [Fact]
    public async Task Post_Invalid_KeepsEnteredValuesAndProviderList()
    {
        var html = await (await PostAsync(NewClient(), Valid(("Input.Email", "not-an-email"), ("Input.Provider", "beta-eor")))).Content
            .ReadAsStringAsync(TestContext.Current.CancellationToken);

        html.ShouldContain("value=\"Ann Lee\"", Case.Sensitive);
        SelectedValue(html, "Input_Topic").ShouldBe("listing");
        SelectedValue(html, "Input_Provider").ShouldBe("beta-eor");
        OptionValues(html, "Input_Provider").ShouldBe(["", "alpha-eor", "beta-eor", "thin-co"]);
        Html.Canonical(html).ShouldBe("https://eorprovider.com/contact");
    }

    [Fact]
    public async Task Post_BodyOverSizeLimit_Returns413AndSavesNothing()
    {
        var response = await PostAsync(NewClient(), Valid(("Input.Company", new string('c', ContactPageModel.MaxRequestBytes))));

        response.StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
        (await _factory.QueryAsync(db => db.ContactMessages.CountAsync())).ShouldBe(0);
    }

    [Fact]
    public async Task Post_WithoutAntiforgeryToken_Returns400AndSavesNothing()
    {
        var client = NewClient();
        await ReadAsync(client, "/contact"); // has the antiforgery cookie, but the form field is missing

        using var content = new FormUrlEncodedContent(Valid());
        var response = await client.PostAsync(new Uri("/contact", UriKind.Relative), content, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await _factory.QueryAsync(db => db.ContactMessages.CountAsync())).ShouldBe(0);
    }

    [Fact]
    public async Task Post_TokenFromAnotherClient_Returns400AndSavesNothing()
    {
        var token = await TokenAsync(NewClient());
        var client = NewClient();
        await ReadAsync(client, "/contact"); // own cookie, foreign token

        using var content = new FormUrlEncodedContent([.. Valid(), new("__RequestVerificationToken", token)]);
        var response = await client.PostAsync(new Uri("/contact", UriKind.Relative), content, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await _factory.QueryAsync(db => db.ContactMessages.CountAsync())).ShouldBe(0);
    }

    [Fact]
    public async Task Post_HoneypotFilled_Redirects303WithoutSaving()
    {
        var response = await PostAsync(NewClient(), Valid(("website", "https://spam.example")));

        response.StatusCode.ShouldBe(HttpStatusCode.SeeOther);
        response.Headers.Location!.OriginalString.ShouldBe("/contact/thanks");
        (await _factory.QueryAsync(db => db.ContactMessages.CountAsync())).ShouldBe(0);
    }

    [Fact]
    public async Task Post_HoneypotFilledWithInvalidFields_Redirects303WithoutSaving()
    {
        var response = await PostAsync(NewClient(), [new("Input.Name", ""), new("website", "x")]);

        response.StatusCode.ShouldBe(HttpStatusCode.SeeOther);
        (await _factory.QueryAsync(db => db.ContactMessages.CountAsync())).ShouldBe(0);
    }

    [Fact]
    public async Task Post_HoneypotWhitespaceOnly_IsSaved()
    {
        var response = await PostAsync(NewClient(), Valid(("website", "  ")));

        response.StatusCode.ShouldBe(HttpStatusCode.SeeOther);
        (await _factory.QueryAsync(db => db.ContactMessages.CountAsync())).ShouldBe(1);
    }

    // ---- rate limit ----

    [Fact]
    public async Task Post_PastLimitFromSameIp_Returns429AndSavesNoMore()
    {
        var client = NewClient("198.51.100.1");
        for (var i = 0; i < SiteRateLimits.ContactPermitLimit; i++)
        {
            (await PostAsync(client, Valid())).StatusCode.ShouldBe(HttpStatusCode.SeeOther);
        }

        var response = await PostAsync(client, Valid());

        response.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        (await _factory.QueryAsync(db => db.ContactMessages.CountAsync())).ShouldBe(SiteRateLimits.ContactPermitLimit);
    }

    [Fact]
    public async Task Post_InvalidAndHoneypotPosts_CountTowardLimit()
    {
        var client = NewClient("198.51.100.2");
        for (var i = 0; i < SiteRateLimits.ContactPermitLimit; i++)
        {
            var fields = i % 2 == 0 ? Valid(("Input.Email", "bad")) : Valid(("website", "spam"));
            (await PostAsync(client, fields)).StatusCode.ShouldNotBe(HttpStatusCode.TooManyRequests);
        }

        (await PostAsync(client, Valid())).StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        (await _factory.QueryAsync(db => db.ContactMessages.CountAsync())).ShouldBe(0);
    }

    [Fact]
    public async Task Get_AfterPostLimitReached_StillReturns200()
    {
        var client = NewClient("198.51.100.3");
        await ExhaustAsync(client);

        for (var i = 0; i <= SiteRateLimits.ContactPermitLimit; i++)
        {
            (await client.GetAsync(new Uri("/contact", UriKind.Relative), TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        (await client.GetAsync(new Uri("/contact/thanks", UriKind.Relative), TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Post_OtherIpAfterOneIsLimited_IsAccepted()
    {
        await ExhaustAsync(NewClient("198.51.100.4"));

        var response = await PostAsync(NewClient("198.51.100.5"), Valid());

        response.StatusCode.ShouldBe(HttpStatusCode.SeeOther);
    }

    [Fact]
    public async Task Get_ManyContactPageViews_DoNotUseUpPostLimit()
    {
        var client = NewClient("198.51.100.6");
        for (var i = 0; i <= SiteRateLimits.ContactPermitLimit * 2; i++)
        {
            await ReadAsync(client, "/contact");
        }

        (await PostAsync(client, Valid())).StatusCode.ShouldBe(HttpStatusCode.SeeOther);
    }

    // ---- caching ----

    [Fact]
    public async Task Get_ContactFromTwoClients_GetsDifferentAntiforgeryTokens()
    {
        var first = await TokenAsync(NewClient());
        var second = await TokenAsync(NewClient());

        second.ShouldNotBe(first);
    }

    [Theory]
    [InlineData("/contact")]
    [InlineData("/contact/thanks")]
    public async Task Get_ContactPageTwice_IsNotOutputCached(string url)
    {
        await ReadAsync(NewClient(), url);

        var response = await NewClient().GetAsync(new Uri(url, UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.Age.ShouldBeNull();
    }

    [Fact]
    public async Task Get_CachedPublicPageTwice_HasAgeHeader()
    {
        // Control: proves the Age assert above would catch an output-cached page.
        await ReadAsync(NewClient(), "/about");

        var response = await NewClient().GetAsync(new Uri("/about", UriKind.Relative), TestContext.Current.CancellationToken);

        response.Headers.Age.ShouldNotBeNull();
    }

    // ---- /contact/thanks ----

    [Fact]
    public async Task GetThanks_Returns200NoIndexWithCanonical()
    {
        var html = await ReadAsync(NewClient(), "/contact/thanks");

        Html.H1Count(html).ShouldBe(1);
        Html.Robots(html).ShouldBe(PageMeta.NoIndexRobots);
        Html.Canonical(html).ShouldBe("https://eorprovider.com/contact/thanks");
        html.ShouldContain("<a href=\"/\">", Case.Sensitive);
    }

    // ---- helpers ----

    /// <summary>A cookie-keeping client that does not follow redirects, sending <paramref name="ip"/> as the client IP.</summary>
    private HttpClient NewClient(string ip = DefaultIp)
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Add(ClientIpHeader, ip);
        return client;
    }

    private static async Task<string> ReadAsync(HttpClient client, string url)
    {
        var response = await client.GetAsync(new Uri(url, UriKind.Relative), TestContext.Current.CancellationToken);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, body);
        return body;
    }

    private static async Task<string> TokenAsync(HttpClient client)
    {
        var match = TokenInput().Match(await ReadAsync(client, "/contact"));
        match.Success.ShouldBeTrue("/contact has no antiforgery token");
        return match.Groups[1].Value;
    }

    /// <summary>Posts <paramref name="fields"/> to /contact with a token read from the form (the GET is not rate limited).</summary>
    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, IEnumerable<KeyValuePair<string, string>> fields)
    {
        var token = await TokenAsync(client);
        using var content = new FormUrlEncodedContent([.. fields, new("__RequestVerificationToken", token)]);
        return await client.PostAsync(new Uri("/contact", UriKind.Relative), content, TestContext.Current.CancellationToken);
    }

    private static async Task ExhaustAsync(HttpClient client)
    {
        for (var i = 0; i < SiteRateLimits.ContactPermitLimit; i++)
        {
            await PostAsync(client, Valid());
        }

        (await PostAsync(client, Valid())).StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }

    /// <summary>A valid form, with <paramref name="overrides"/> replacing fields by name.</summary>
    private static List<KeyValuePair<string, string>> Valid(params (string Key, string Value)[] overrides)
    {
        var fields = new Dictionary<string, string>
        {
            ["Input.Name"] = "Ann Lee",
            ["Input.Email"] = "ann@acme.example",
            ["Input.Company"] = "Acme",
            ["Input.Topic"] = "listing",
            ["Input.Provider"] = "",
            ["Input.Message"] = "Please list Acme EOR, pricing at https://acme.example/pricing.",
            ["website"] = "",
        };
        foreach (var (key, value) in overrides)
        {
            fields[key] = value;
        }

        return [.. fields];
    }

    private static string? SelectedValue(string html, string selectId)
    {
        var selected = Options(html, selectId).Where(m => m.Groups["selected"].Success).ToList();
        selected.Count.ShouldBeLessThanOrEqualTo(1, $"{selectId} has several selected options");
        return selected.Count == 0 ? null : selected[0].Groups["value"].Value;
    }

    private static List<string> OptionValues(string html, string selectId) =>
        Options(html, selectId).Select(m => m.Groups["value"].Value).ToList();

    private static MatchCollection Options(string html, string selectId) =>
        OptionTag().Matches(Html.Slice(html, $"id=\"{selectId}\"", "</select>"));

    /// <summary>The validation message shown for <c>Input.<paramref name="field"/></c>, or null when it has none.</summary>
    private static string? FieldError(string html, string field)
    {
        var match = Regex.Match(
            html,
            $"<span class=\"[^\"]*field-validation-error[^\"]*\" data-valmsg-for=\"Input\\.{field}\"[^>]*>([^<]*)</span>");
        return match.Success ? WebUtility.HtmlDecode(match.Groups[1].Value) : null;
    }

    [GeneratedRegex("<option value=\"(?<value>[^\"]*)\"(?<selected> selected=\"selected\")?>")]
    private static partial Regex OptionTag();

    [GeneratedRegex("<input name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex TokenInput();
}
