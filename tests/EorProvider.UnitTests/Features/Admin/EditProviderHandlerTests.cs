using EorProvider.Api.Features.Admin.EditProvider;

namespace EorProvider.UnitTests.Features.Admin;

public sealed class EditProviderHandlerTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\r\n \n\t\n")]
    public void NormalizeDescription_NullOrBlank_ReturnsNull(string? value) =>
        EditProviderHandler.NormalizeDescription(value).ShouldBeNull();

    [Fact]
    public void NormalizeDescription_CrLf_BecomesLf() =>
        EditProviderHandler.NormalizeDescription("One.\r\nTwo.\r\n\r\nThree.").ShouldBe("One.\nTwo.\n\nThree.");

    [Fact]
    public void NormalizeDescription_LoneCr_BecomesLf() =>
        EditProviderHandler.NormalizeDescription("One.\rTwo.").ShouldBe("One.\nTwo.");

    [Fact]
    public void NormalizeDescription_ThreeOrMoreNewlines_CollapseToOneBlankLine() =>
        EditProviderHandler.NormalizeDescription("One.\n\n\n\n\nTwo.").ShouldBe("One.\n\nTwo.");

    [Fact]
    public void NormalizeDescription_WhitespaceOnlyLines_CountAsBlankLines() =>
        EditProviderHandler.NormalizeDescription("One.\n   \n\t\n  \nTwo.").ShouldBe("One.\n\nTwo.");

    [Fact]
    public void NormalizeDescription_TrailingSpacesOfLines_AreTrimmed() =>
        EditProviderHandler.NormalizeDescription("One.   \nTwo.\t").ShouldBe("One.\nTwo.");

    [Fact]
    public void NormalizeDescription_LeadingAndTrailingBlankLines_AreTrimmed() =>
        EditProviderHandler.NormalizeDescription("\n\n  One.\n\nTwo.\n\n\n").ShouldBe("One.\n\nTwo.");

    [Fact]
    public void NormalizeDescription_SingleLineBreak_IsKept() =>
        EditProviderHandler.NormalizeDescription("One.\nTwo.").ShouldBe("One.\nTwo.");

    [Fact]
    public void NormalizeDescription_Markup_IsKeptAsPlainText() =>
        EditProviderHandler.NormalizeDescription("<b>Bold</b> & co").ShouldBe("<b>Bold</b> & co");
}
