using EorProvider.Api.Infrastructure.Web;

namespace EorProvider.UnitTests.Infrastructure.Web;

public sealed class McpSetupTests
{
    [Fact]
    public void ProtocolVersions_Always_NonEmpty() =>
        McpSetup.ProtocolVersions.ShouldNotBeEmpty();

    [Fact]
    public void ProtocolVersions_Always_NewestFirstWithoutDuplicates() =>
        McpSetup.ProtocolVersions.ShouldBe(McpSetup.ProtocolVersions.Distinct().OrderDescending(StringComparer.Ordinal));

    [Fact]
    public void ProtocolVersions_Always_AreIsoDates() =>
        McpSetup.ProtocolVersions.Where(v => !DateOnly.TryParseExact(v, "yyyy-MM-dd", out _)).ShouldBeEmpty();

    [Fact]
    public void ServerName_Always_IsReverseDnsOfSiteDomain() =>
        McpSetup.ServerName.ShouldStartWith("com.eorprovider/");

    [Theory]
    [InlineData("search_eor_providers")]
    [InlineData("list_eor_countries")]
    [InlineData("get_eor_provider")]
    [InlineData("pageUrl")]
    public void Instructions_Always_NameToolsAndCitation(string expected) =>
        McpSetup.Instructions.ShouldContain(expected, Case.Sensitive);

    [Fact]
    public void Instructions_Always_SayEditorsSetTheOrder() =>
        McpSetup.Instructions.ShouldContain("the EOR Provider editors set the list order", Case.Sensitive);

    [Theory]
    [InlineData("sort by")]
    [InlineData("completeness")]
    public void Instructions_Always_OfferNoSorting(string removed) =>
        McpSetup.Instructions.ShouldNotContain(removed);
}
