using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Web;

namespace EorProvider.UnitTests.Infrastructure.Web;

public sealed class ApiEnumsTests
{
    [Theory]
    [InlineData(EntityModel.OwnedEntities, "owned-entities")]
    [InlineData(EntityModel.Unknown, "unknown")]
    public void Name_EntityModel_IsKebabCase(EntityModel value, string expected) =>
        ApiEnums.Name(value).ShouldBe(expected);

    [Fact]
    public void Name_PricePeriod_IsKebabCase() =>
        ApiEnums.Name(PricePeriod.PerEmployeeMonth).ShouldBe("per-employee-month");

    [Fact]
    public void Name_LetterThenDigit_StaysTogether() =>
        ApiEnums.Name(RatingPlatform.G2).ShouldBe("g2");

    [Fact]
    public void Names_PriceStatus_AreInDeclarationOrder() =>
        ApiEnums.Names<PriceStatus>().ShouldBe(["published", "quote-only", "not-disclosed"]);

    [Theory]
    [InlineData("owned-entities")]
    [InlineData("OwnedEntities")]
    [InlineData("OWNED-ENTITIES")]
    [InlineData("ownedentities")]
    [InlineData("  owned-entities  ")]
    public void TryParse_KebabOrCSharpName_ReturnsValue(string input)
    {
        ApiEnums.TryParse<EntityModel>(input, out var value).ShouldBeTrue();

        value.ShouldBe(EntityModel.OwnedEntities);
    }

    [Fact]
    public void TryParse_EveryName_RoundTrips()
    {
        foreach (var expected in Enum.GetValues<TermKind>())
        {
            ApiEnums.TryParse<TermKind>(ApiEnums.Name(expected), out var parsed).ShouldBeTrue(expected.ToString());
            parsed.ShouldBe(expected);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("1")]
    [InlineData("0")]
    [InlineData("owned")]
    [InlineData("owned_entities")]
    [InlineData("owned-entities-x")]
    public void TryParse_UnknownEmptyOrNumber_ReturnsFalse(string? input)
    {
        ApiEnums.TryParse<EntityModel>(input, out var value).ShouldBeFalse();

        value.ShouldBe(default);
    }
}
