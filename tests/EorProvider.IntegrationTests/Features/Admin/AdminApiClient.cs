using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Http;

namespace EorProvider.IntegrationTests.Features.Admin;

/// <summary>
/// The admin API (<c>/api/admin/*</c>) with header <c>X-Import-Key</c> set to <see cref="AdminClient.Key"/> (configure the factory
/// with <c>ImportApiKey = AdminClient.Key</c>), plus helpers to send JSON and read results and validation errors.
/// </summary>
public sealed class AdminApiClient
{
    public const string Header = "X-Import-Key";

    public AdminApiClient(ApiFactory factory, string? key = AdminClient.Key)
    {
        ArgumentNullException.ThrowIfNull(factory);
        Http = factory.CreateClient();
        if (key is not null)
        {
            Http.DefaultRequestHeaders.Add(Header, key);
        }
    }

    public HttpClient Http { get; }

    public static string Providers(string relative = "") => "/api/admin/providers" + relative;

    public Task<HttpResponseMessage> GetAsync(string url) =>
        Http.GetAsync(new Uri(url, UriKind.Relative), TestContext.Current.CancellationToken);

    public Task<HttpResponseMessage> DeleteAsync(string url) =>
        Http.DeleteAsync(new Uri(url, UriKind.Relative), TestContext.Current.CancellationToken);

    public Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, object body) =>
        SendRawAsync(method, url, JsonContent.Create(body, body.GetType()));

    /// <summary>Sends <paramref name="json"/> as-is with content type application/json.</summary>
    public Task<HttpResponseMessage> SendJsonTextAsync(HttpMethod method, string url, string json) =>
        SendRawAsync(method, url, new StringContent(json, Encoding.UTF8, "application/json"));

    public async Task<HttpResponseMessage> SendRawAsync(HttpMethod method, string url, HttpContent content)
    {
        using var request = new HttpRequestMessage(method, new Uri(url, UriKind.Relative)) { Content = content };
        return await Http.SendAsync(request, TestContext.Current.CancellationToken);
    }

    /// <summary>Asserts <paramref name="expected"/> and reads the JSON body as <typeparamref name="T"/>.</summary>
    public static async Task<T> ReadAsync<T>(HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(response);
        response.StatusCode.ShouldBe(expected, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return (await response.Content.ReadFromJsonAsync<T>(TestContext.Current.CancellationToken)).ShouldNotBeNull();
    }

    /// <summary>Asserts a 400 (or <paramref name="expected"/>) validation problem and returns its errors by field.</summary>
    public static async Task<IDictionary<string, string[]>> ErrorsAsync(
        HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.BadRequest)
    {
        var problem = await ReadAsync<HttpValidationProblemDetails>(response, expected);
        return problem.Errors;
    }
}
