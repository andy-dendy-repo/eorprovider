using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.IntegrationTests.Features.Admin;

/// <summary>
/// A client for the admin API (<c>/api/admin/providers</c>) that sends the <c>X-Import-Key</c> header, plus readers for JSON
/// bodies and ValidationProblem errors. The factory must set <c>ImportApiKey = AdminClient.Key</c>.
/// </summary>
public sealed class AdminApiClient
{
    public const string Prefix = "/api/admin/providers";

    public AdminApiClient(ApiFactory factory, string? key = AdminClient.Key)
    {
        ArgumentNullException.ThrowIfNull(factory);
        Http = factory.CreateClient();
        if (key is not null)
        {
            Http.DefaultRequestHeaders.Add("X-Import-Key", key);
        }
    }

    public HttpClient Http { get; }

    /// <summary><c>/api/admin/providers</c> + <paramref name="relative"/> (e.g. <c>/5/prices</c>).</summary>
    public static string Url(string relative = "") => Prefix + relative;

    public Task<HttpResponseMessage> GetAsync(string relative) => SendAsync(HttpMethod.Get, relative);

    public Task<HttpResponseMessage> DeleteAsync(string relative) => SendAsync(HttpMethod.Delete, relative);

    public Task<HttpResponseMessage> PostAsync(string relative, object? body) => SendAsync(HttpMethod.Post, relative, body);

    public Task<HttpResponseMessage> PutAsync(string relative, object? body) => SendAsync(HttpMethod.Put, relative, body);

    public Task<HttpResponseMessage> PatchAsync(string relative, object? body) => SendAsync(HttpMethod.Patch, relative, body);

    /// <summary>Sends <paramref name="body"/> as JSON (a string is sent as-is, as raw JSON).</summary>
    public async Task<HttpResponseMessage> SendAsync(HttpMethod method, string relative, object? body = null)
    {
        using var request = new HttpRequestMessage(method, new Uri(Url(relative), UriKind.Relative));
        request.Content = body switch
        {
            null => null,
            string raw => new StringContent(raw, Encoding.UTF8, "application/json"),
            _ => JsonContent.Create(body),
        };
        return await Http.SendAsync(request, TestContext.Current.CancellationToken);
    }

    /// <summary>Asserts the status and parses the JSON body.</summary>
    public static async Task<JsonElement> JsonAsync(HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        ArgumentNullException.ThrowIfNull(response);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(expected, body);
        return JsonDocument.Parse(body).RootElement.Clone();
    }

    /// <summary>Asserts a 400 ValidationProblem and returns its errors.</summary>
    public static async Task<IDictionary<string, string[]>> ErrorsAsync(HttpResponseMessage response)
    {
        ArgumentNullException.ThrowIfNull(response);
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(TestContext.Current.CancellationToken);
        return problem.ShouldNotBeNull().Errors;
    }

    /// <summary>The id of the provider with <paramref name="slug"/> (hidden ones too).</summary>
    public static Task<int> IdAsync(ApiFactory factory, string slug)
    {
        ArgumentNullException.ThrowIfNull(factory);
        return factory.QueryAsync(db => db.Providers.IgnoreQueryFilters().Where(p => p.Slug == slug).Select(p => p.Id).SingleAsync());
    }
}
