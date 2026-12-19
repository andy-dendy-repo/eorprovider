using EorProvider.Api.Features.Providers.GetProvider;

namespace EorProvider.UnitTests.Features.Providers;

public sealed class RetiredProviderSlugsTests
{
    [Theory]
    [InlineData("employer-of-record-netherlands")]
    [InlineData("EMPLOYER-OF-RECORD-NETHERLANDS")]
    [InlineData("Employer-Of-Record-Netherlands")]
    public void Target_RetiredSlugAnyCase_IsEmployerOfRecordServicePage(string slug) =>
        RetiredProviderSlugs.Target(slug).ShouldBe("/services/employer-of-record");

    [Theory]
    [InlineData("alpha-eor")]
    [InlineData("employer-of-record")]
    [InlineData("employer-of-record-germany")]
    [InlineData("")]
    public void Target_OtherSlug_IsNull(string slug) =>
        RetiredProviderSlugs.Target(slug).ShouldBeNull();

    [Fact]
    public void Target_Null_IsNull() =>
        RetiredProviderSlugs.Target(null).ShouldBeNull();
}
