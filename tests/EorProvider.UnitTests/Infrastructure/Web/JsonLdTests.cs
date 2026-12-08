using System.Text.Json;
using EorProvider.Api.Infrastructure.Web;

namespace EorProvider.UnitTests.Infrastructure.Web;

public sealed class JsonLdTests
{
    private static readonly string[] Aliases = ["acme"];

    [Fact]
    public void Node_Always_PutsTypeFirst() =>
        JsonLd.Node("Organization", ("name", "Acme")).Keys.First().ShouldBe("@type");

    [Fact]
    public void Node_NullValue_IsLeftOut() =>
        JsonLd.Node("Organization", ("name", "Acme"), ("url", null)).Keys.ShouldBe(["@type", "name"]);

    [Fact]
    public void Node_EmptyCollection_IsLeftOut() =>
        JsonLd.Node("Organization", ("alternateName", Array.Empty<string>()), ("sameAs", new List<string>())).Keys.ShouldBe(["@type"]);

    [Fact]
    public void Node_ZeroAndNonEmptyCollection_AreKept()
    {
        var node = JsonLd.Node("Thing", ("position", 0), ("alternateName", Aliases));

        node["position"].ShouldBe(0);
        node["alternateName"].ShouldBeSameAs(Aliases);
    }

    [Fact]
    public void Graph_Nodes_WrapsInSchemaOrgContextAndSkipsNulls()
    {
        using var json = JsonDocument.Parse(JsonLd.Graph([JsonLd.Node("WebSite", ("name", "Site")), null]));

        json.RootElement.GetProperty("@context").GetString().ShouldBe("https://schema.org");
        var node = json.RootElement.GetProperty("@graph").EnumerateArray().ShouldHaveSingleItem();
        node.GetProperty("@type").GetString().ShouldBe("WebSite");
    }

    [Fact]
    public void Graph_NameWithScriptTag_EscapesAngleBrackets()
    {
        const string name = "Evil </script><script>alert(1)</script>";

        var json = JsonLd.Graph([JsonLd.Node("Organization", ("name", name))]);

        json.ShouldNotContain("<");
        json.ShouldNotContain(">");
    }

    [Fact]
    public void Graph_NameWithScriptTag_RoundTripsToOriginalText()
    {
        const string name = "Evil </script><script>alert(1)</script>";

        using var json = JsonDocument.Parse(JsonLd.Graph([JsonLd.Node("Organization", ("name", name))]));

        json.RootElement.GetProperty("@graph")[0].GetProperty("name").GetString().ShouldBe(name);
    }

    [Fact]
    public void Graph_NestedNodes_KeepNullsOut()
    {
        var json = JsonLd.Graph([JsonLd.Node("FAQPage", ("mainEntity", new List<object> { JsonLd.Node("Question", ("name", "Q"), ("url", null)) }))]);

        json.ShouldNotContain("url");
        json.ShouldNotContain("null");
    }
}
