using EorProvider.Api.Infrastructure.Web;

namespace EorProvider.UnitTests.Infrastructure.Web;

public sealed class AdminSettingsTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Ctor_NotConfigured_IsDisabled(string? path)
    {
        var settings = new AdminSettings(path);

        settings.Path.ShouldBeNull();
        settings.Enabled.ShouldBeFalse();
    }

    [Fact]
    public void Ctor_NotConfigured_RootThrows() =>
        Should.Throw<InvalidOperationException>(() => new AdminSettings(null).Root);

    [Theory]
    [InlineData("k3x-admin-9q")]
    [InlineData("12345678")]
    [InlineData("Under_Score-and-Dash")]
    public void Ctor_ValidPath_IsEnabled(string path)
    {
        var settings = new AdminSettings(path);

        settings.Path.ShouldBe(path);
        settings.Enabled.ShouldBeTrue();
        settings.Root.ShouldBe("/" + path);
    }

    [Fact]
    public void Ctor_SurroundingWhitespace_IsTrimmed() =>
        new AdminSettings(" k3x-admin-9q\n").Path.ShouldBe("k3x-admin-9q");

    [Fact]
    public void Ctor_LengthBounds_AreAccepted()
    {
        new AdminSettings(new string('a', 8)).Enabled.ShouldBeTrue();
        new AdminSettings(new string('a', 64)).Enabled.ShouldBeTrue();
    }

    [Theory]
    [InlineData("abcdefg")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    [InlineData("/k3x-admin-9q")]
    [InlineData("k3x-admin-9q/")]
    [InlineData("k3x/admin/9q")]
    [InlineData("k3x admin 9q")]
    [InlineData("k3x.admin.9q")]
    [InlineData("k3x%2Fadmin")]
    [InlineData("k3x-admin-ä9")]
    [InlineData("k3x-admin?x=1")]
    [InlineData("k3x-admin\n9q")]
    public void Ctor_InvalidPath_Throws(string path)
    {
        var error = Should.Throw<InvalidOperationException>(() => new AdminSettings(path));

        error.Message.ShouldContain("Admin:Path");
    }

    [Theory]
    [InlineData("not-found")]
    [InlineData("NOT-FOUND")]
    [InlineData("providers")]
    [InlineData("Providers")]
    [InlineData(" providers ")]
    [InlineData("developers")]
    [InlineData("Developers")]
    [InlineData("services")]
    [InlineData("Services")]
    public void Ctor_ReservedSegment_Throws(string path)
    {
        var error = Should.Throw<InvalidOperationException>(() => new AdminSettings(path));

        error.Message.ShouldContain("the site already uses that path");
    }

    [Theory]
    [InlineData("", "/k3x-admin-9q/")]
    [InlineData("login", "/k3x-admin-9q/login")]
    [InlineData("/providers/new", "/k3x-admin-9q/providers/new")]
    [InlineData("providers/7/delete", "/k3x-admin-9q/providers/7/delete")]
    public void Url_Relative_IsUnderRoot(string relative, string expected) =>
        new AdminSettings("k3x-admin-9q").Url(relative).ShouldBe(expected);

    [Fact]
    public void Url_NoArgument_IsAdminHome() =>
        new AdminSettings("k3x-admin-9q").Url().ShouldBe("/k3x-admin-9q/");

    [Theory]
    [InlineData("/k3x-admin-9q")]
    [InlineData("/k3x-admin-9q/")]
    [InlineData("/k3x-admin-9q/providers/new")]
    [InlineData("/k3x-admin-9q?q=alpha")]
    public void IsAdminUrl_AdminUrl_IsTrue(string url) =>
        new AdminSettings("k3x-admin-9q").IsAdminUrl(url).ShouldBeTrue();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("/")]
    [InlineData("/about")]
    [InlineData("/K3X-ADMIN-9Q/")]
    [InlineData("/k3x-admin-9qX")]
    [InlineData("/k3x-admin-9q-other/")]
    [InlineData("k3x-admin-9q/")]
    [InlineData("//evil.com/k3x-admin-9q/")]
    [InlineData("https://evil.com/k3x-admin-9q/")]
    [InlineData("/k3x-admin-9q/../../about")]
    public void IsAdminUrl_OtherUrl_IsFalse(string? url) =>
        new AdminSettings("k3x-admin-9q").IsAdminUrl(url).ShouldBeFalse();

    [Fact]
    public void IsAdminUrl_Disabled_IsFalse() =>
        new AdminSettings(null).IsAdminUrl("/k3x-admin-9q/").ShouldBeFalse();
}
