using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace EorProvider.IntegrationTests.Features.Admin;

/// <summary>
/// A browser-like client for the admin pages: keeps cookies, does not follow redirects, and posts forms with the antiforgery token
/// read from a rendered page (tokens are bound to the cookie and the user, so read one after logging in).
/// </summary>
public sealed partial class AdminClient
{
    public const string Path = "test-admin-path";
    public const string Key = "test-admin-key";

    public AdminClient(ApiFactory factory, string path = Path, Uri? baseAddress = null)
    {
        ArgumentNullException.ThrowIfNull(factory);
        Http = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = baseAddress ?? new Uri("http://localhost"),
        });
        Root = "/" + path;
    }

    public HttpClient Http { get; }

    /// <summary>The admin root without trailing slash, e.g. <c>/test-admin-path</c>.</summary>
    public string Root { get; }

    public string Url(string relative = "") => Root + "/" + relative;

    public Task<HttpResponseMessage> GetAsync(string url) =>
        Http.GetAsync(new Uri(url, UriKind.Relative), TestContext.Current.CancellationToken);

    public async Task<string> ReadAsync(string url, HttpStatusCode expected = HttpStatusCode.OK)
    {
        var response = await GetAsync(url);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(expected, body);
        return body;
    }

    /// <summary>The antiforgery token of the first form on <paramref name="pageUrl"/>.</summary>
    public async Task<string> TokenAsync(string pageUrl)
    {
        var match = TokenInput().Match(await ReadAsync(pageUrl));
        match.Success.ShouldBeTrue($"{pageUrl} has no antiforgery token");
        return match.Groups[1].Value;
    }

    /// <summary>Posts <paramref name="fields"/> to <paramref name="url"/> with a token read from <paramref name="tokenPage"/> (default: the same URL).</summary>
    public async Task<HttpResponseMessage> PostFormAsync(
        string url, IEnumerable<KeyValuePair<string, string>> fields, string? tokenPage = null)
    {
        var token = await TokenAsync(tokenPage ?? url);
        return await PostRawAsync(url, [.. fields, new("__RequestVerificationToken", token)]);
    }

    /// <summary>Posts exactly <paramref name="fields"/> (no token added).</summary>
    public async Task<HttpResponseMessage> PostRawAsync(string url, IEnumerable<KeyValuePair<string, string>> fields)
    {
        using var content = new FormUrlEncodedContent(fields);
        return await Http.PostAsync(new Uri(url, UriKind.Relative), content, TestContext.Current.CancellationToken);
    }

    /// <summary>Submits the login form (token from the login page) with <paramref name="key"/>.</summary>
    public Task<HttpResponseMessage> LoginAsync(string key = Key, string? returnUrl = null)
    {
        var url = Url("login") + (returnUrl is null ? string.Empty : "?ReturnUrl=" + Uri.EscapeDataString(returnUrl));
        return PostFormAsync(url, [new("Key", key)], Url("login"));
    }

    /// <summary>Logs in and asserts it worked.</summary>
    public async Task<AdminClient> SignedInAsync(string key = Key)
    {
        var response = await LoginAsync(key);
        response.StatusCode.ShouldBe(HttpStatusCode.Redirect, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return this;
    }

    /// <summary>Path and query of a redirect's Location (cookie auth writes absolute URLs, LocalRedirect relative ones).</summary>
    public static string Location(HttpResponseMessage response)
    {
        ArgumentNullException.ThrowIfNull(response);
        var location = response.Headers.Location;
        location.ShouldNotBeNull("response has no Location header");
        return location.IsAbsoluteUri ? location.PathAndQuery : location.OriginalString;
    }

    [GeneratedRegex("<input name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex TokenInput();
}
