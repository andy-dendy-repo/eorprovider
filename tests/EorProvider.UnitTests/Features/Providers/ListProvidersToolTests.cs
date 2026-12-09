using EorProvider.Api.Domain;
using EorProvider.Api.Features.Providers.ListProviders;

namespace EorProvider.UnitTests.Features.Providers;

public sealed class ListProvidersToolTests
{
    [Fact]
    public void ServiceNames_Always_MatchProviderServicesWithoutNone() =>
        ListProvidersTool.ServiceNames.Split(", ").ShouldBe(
            Enum.GetNames<ProviderServices>().Where(name => name != nameof(ProviderServices.None)));

    [Fact]
    public void EntityModelNames_Always_MatchEntityModel() =>
        ListProvidersTool.EntityModelNames.Split(", ").ShouldBe(Enum.GetNames<EntityModel>());

    [Fact]
    public void DefaultPageSize_Always_IsWithinApiLimit() =>
        ListProvidersTool.DefaultPageSize.ShouldBeInRange(1, ListProvidersQuery.MaxPageSize);

    [Theory]
    [InlineData("q", "text")]
    [InlineData("country", "countries")]
    [InlineData("service", "services")]
    [InlineData("entityModel", "entityModels")]
    [InlineData("pageSize", "pageSize")]
    [InlineData("ownedEntity", "ownedEntity")]
    [InlineData("sort", "sort")]
    public void ErrorMessage_QueryKey_UsesToolParameterName(string queryKey, string parameter) =>
        ListProvidersTool.ErrorMessage(new Dictionary<string, string[]> { [queryKey] = ["Bad value."] })
            .ShouldBe($"Invalid arguments:\n{parameter}: Bad value.");

    [Fact]
    public void ErrorMessage_SeveralErrors_OneLinePerParameterMessagesJoined() =>
        ListProvidersTool.ErrorMessage(new Dictionary<string, string[]>
        {
            ["service"] = ["Use one or more of: Eor."],
            ["pageSize"] = ["Use a number from 1 to 200.", "Second."],
        })
            .ShouldBe("Invalid arguments:\nservices: Use one or more of: Eor.\npageSize: Use a number from 1 to 200. Second.");

    [Fact]
    public void ErrorMessage_Null_Throws() =>
        Should.Throw<ArgumentNullException>(() => ListProvidersTool.ErrorMessage(null!));
}
