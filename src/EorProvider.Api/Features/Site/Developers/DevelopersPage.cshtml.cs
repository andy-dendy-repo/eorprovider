using System.Text.Json;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace EorProvider.Api.Features.Site.Developers;

/// <summary><c>/developers</c>: how to use the data through the MCP server (<see cref="McpSetup"/>) and the JSON API.</summary>
public sealed class DevelopersPageModel(SiteSettings site, IConfiguration configuration) : PageModel
{
    public const string Path = "/developers";

    public const string Description =
        "Use EOR Provider data in Claude, ChatGPT, Cursor or your own code: a free public MCP server with 3 tools and a JSON API, read-only, no API key.";

    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    /// <summary>Absolute MCP endpoint URL, e.g. <c>https://eorprovider.com/mcp</c>.</summary>
    public string McpUrl => site.Absolute(McpSetup.Path);

    /// <summary>Requests per minute per IP shared by the MCP server and the JSON API (<c>RateLimit:PermitPerMinute</c>).</summary>
    public int PermitPerMinute { get; private set; }

    public string ClaudeCodeCommand => $"claude mcp add --transport http eorprovider {McpUrl}";

    /// <summary><c>~/.cursor/mcp.json</c>.</summary>
    public string CursorConfig => JsonSerializer.Serialize(
        new Dictionary<string, object> { ["mcpServers"] = new Dictionary<string, object> { ["eorprovider"] = new { url = McpUrl } } },
        Indented);

    /// <summary><c>.vscode/mcp.json</c>.</summary>
    public string VsCodeConfig => JsonSerializer.Serialize(
        new Dictionary<string, object> { ["servers"] = new Dictionary<string, object> { ["eorprovider"] = new { type = "http", url = McpUrl } } },
        Indented);

    /// <summary>Absolute URL of a site path (not named <c>Url</c>: that would hide <see cref="PageModel.Url"/>).</summary>
    public string Absolute(string path) => site.Absolute(path);

    public void OnGet()
    {
        PermitPerMinute = configuration.GetValue("RateLimit:PermitPerMinute", 60);
        var home = site.Absolute("/");
        var page = site.Absolute(Path);
        ViewData[PageMeta.ViewDataKey] = new PageMeta("API and MCP server for EOR provider data | EOR Provider", Description, Path)
        {
            JsonLd = JsonLd.Graph(
            [
                JsonLd.Node("WebPage",
                    ("@id", page), ("url", page), ("name", "API and MCP server"), ("description", Description),
                    ("isPartOf", new Dictionary<string, object?> { ["@type"] = "WebSite", ["name"] = SiteSettings.SiteName, ["url"] = home })),
            ]),
        };
    }
}
