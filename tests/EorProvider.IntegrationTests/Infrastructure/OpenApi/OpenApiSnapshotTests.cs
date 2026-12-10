using System.Net;
using System.Runtime.CompilerServices;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace EorProvider.IntegrationTests.Infrastructure.OpenApi;

/// <summary>
/// The API shapes, pinned: <c>/openapi/v1.json</c> must equal the checked-in <c>openapi.v1.json</c> next to this file, and the admin
/// document (<c>/api/admin/openapi.json</c>) must equal <c>openapi.admin.json</c>. After an intended API change, rewrite them with
/// <c>UPDATE_SNAPSHOTS=1 dotnet test --project tests/EorProvider.IntegrationTests</c> and commit the diff with the change.
/// </summary>
public sealed class OpenApiSnapshotTests : IAsyncLifetime
{
    private const string SnapshotFileName = "openapi.v1.json";
    private const string AdminSnapshotFileName = "openapi.admin.json";
    private const string AdminDocumentUrl = "/api/admin/openapi.json";
    private const string Key = "snapshot-key";

    private readonly ApiFactory _factory = new() { ImportApiKey = Key };

    private static readonly JsonSerializerOptions Indented = new()
    {
        WriteIndented = true,
        NewLine = "\n",
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // keeps "’" and "<" readable in the diff
    };

    [Fact]
    public async Task OpenApiDocument_Get_MatchesCheckedInSnapshot()
    {
        var actual = Normalize(await GetDocumentAsync());
        var path = SnapshotPath();

        if (Environment.GetEnvironmentVariable("UPDATE_SNAPSHOTS") == "1")
        {
            await File.WriteAllTextAsync(path, actual, TestContext.Current.CancellationToken);
            return;
        }

        File.Exists(path).ShouldBeTrue($"No snapshot at {path}. Create it with UPDATE_SNAPSHOTS=1.");
        var expected = (await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken)).ReplaceLineEndings("\n");
        actual.ShouldBe(
            expected,
            "The OpenAPI document changed. If intended, run UPDATE_SNAPSHOTS=1 dotnet test --project tests/EorProvider.IntegrationTests "
            + "and commit openapi.v1.json with the change.");
    }

    [Fact]
    public async Task AdminOpenApiDocument_Get_MatchesCheckedInSnapshot()
    {
        var actual = Normalize(await GetDocumentAsync(_factory, AdminDocumentUrl, Key));
        var path = SnapshotPath(fileName: AdminSnapshotFileName);

        if (Environment.GetEnvironmentVariable("UPDATE_SNAPSHOTS") == "1")
        {
            await File.WriteAllTextAsync(path, actual, TestContext.Current.CancellationToken);
            return;
        }

        File.Exists(path).ShouldBeTrue($"No snapshot at {path}. Create it with UPDATE_SNAPSHOTS=1.");
        var expected = (await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken)).ReplaceLineEndings("\n");
        actual.ShouldBe(
            expected,
            "The admin OpenAPI document changed. If intended, run UPDATE_SNAPSHOTS=1 dotnet test --project tests/EorProvider.IntegrationTests "
            + "and commit openapi.admin.json with the change.");
    }

    [Fact]
    public async Task OpenApiDocument_GetTwice_NormalizesToSameText()
    {
        var first = Normalize(await GetDocumentAsync());

        await using var other = new ApiFactory();
        var second = Normalize(await GetDocumentAsync(other));

        second.ShouldBe(first);
    }

    [Fact]
    public void Normalize_Document_DropsServersAndIndentsWithLf() =>
        Normalize("""{"openapi":"3.1.1","servers":[{"url":"http://localhost"}],"paths":{}}""")
            .ShouldBe("{\n  \"openapi\": \"3.1.1\",\n  \"paths\": {}\n}\n");

    /// <summary>Parse, drop <c>servers</c> (host-dependent), indent with LF, end with a newline.</summary>
    private static string Normalize(string json)
    {
        var document = JsonNode.Parse(json).ShouldNotBeNull().AsObject();
        document.Remove("servers");
        return document.ToJsonString(Indented) + "\n";
    }

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    private Task<string> GetDocumentAsync() => GetDocumentAsync(_factory);

    private static async Task<string> GetDocumentAsync(ApiFactory app, string url = "/openapi/v1.json", string? key = null)
    {
        var client = app.CreateClient();
        if (key is not null)
        {
            client.DefaultRequestHeaders.Add("X-Import-Key", key);
        }

        var response = await client.GetAsync(new Uri(url, UriKind.Relative), TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>The snapshot in the source tree (not bin/), so an update lands in the working copy.</summary>
    private static string SnapshotPath(string fileName = SnapshotFileName, [CallerFilePath] string sourceFile = "") =>
        Path.Combine(Path.GetDirectoryName(sourceFile).ShouldNotBeNull(), fileName);
}
