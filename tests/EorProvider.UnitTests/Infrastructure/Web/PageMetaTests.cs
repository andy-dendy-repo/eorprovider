using EorProvider.Api.Infrastructure.Web;

namespace EorProvider.UnitTests.Infrastructure.Web;

public sealed class PageMetaTests
{
    [Fact]
    public void OgTitle_TitleWithSiteSuffix_DropsSuffix() =>
        new PageMeta("Deel EOR pricing and coverage (2026) | EOR Provider", "d", "/providers/deel").OgTitle
            .ShouldBe("Deel EOR pricing and coverage (2026)");

    [Fact]
    public void OgTitle_TitleWithoutSuffix_IsTitle() =>
        new PageMeta("A very long title", "d", null).OgTitle.ShouldBe("A very long title");
}
