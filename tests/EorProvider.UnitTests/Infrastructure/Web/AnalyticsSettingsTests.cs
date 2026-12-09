using EorProvider.Api.Infrastructure.Web;

namespace EorProvider.UnitTests.Infrastructure.Web;

public sealed class AnalyticsSettingsTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Ctor_NotConfigured_IsDisabled(string? measurementId)
    {
        var settings = new AnalyticsSettings(measurementId);

        settings.MeasurementId.ShouldBeNull();
        settings.Enabled.ShouldBeFalse();
    }

    [Fact]
    public void Ctor_ValidId_IsEnabled()
    {
        var settings = new AnalyticsSettings("G-ABC123XYZ");

        settings.MeasurementId.ShouldBe("G-ABC123XYZ");
        settings.Enabled.ShouldBeTrue();
    }

    [Fact]
    public void Ctor_SurroundingWhitespace_IsTrimmed() =>
        new AnalyticsSettings(" G-ABC123XYZ\n").MeasurementId.ShouldBe("G-ABC123XYZ");

    [Theory]
    [InlineData("G-ABCD")]
    [InlineData("G-ABCDEFGHIJ0123456789")]
    public void Ctor_LengthBounds_IsEnabled(string measurementId) =>
        new AnalyticsSettings(measurementId).Enabled.ShouldBeTrue();

    [Theory]
    [InlineData("g-abc1234")]
    [InlineData("UA-123456-1")]
    [InlineData("G-ABC")]
    [InlineData("G-ABCDEFGHIJ0123456789X")]
    [InlineData("G-ABC123\"><script>")]
    [InlineData("G-ABC 123")]
    public void Ctor_InvalidId_IsDisabled(string measurementId)
    {
        var settings = new AnalyticsSettings(measurementId);

        settings.MeasurementId.ShouldBeNull();
        settings.Enabled.ShouldBeFalse();
    }
}
