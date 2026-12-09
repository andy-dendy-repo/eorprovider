using EorProvider.Api.Infrastructure.Web;
using Microsoft.Extensions.Configuration;

namespace EorProvider.UnitTests.Infrastructure.Web;

public sealed class AccessKeyTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Configured_MissingOrEmpty_IsNull(string? key) =>
        AccessKey.Configured(Config(key)).ShouldBeNull();

    [Fact]
    public void Configured_Set_ReturnsKeyAsIs() =>
        AccessKey.Configured(Config(" secret ")).ShouldBe(" secret ");

    [Fact]
    public void Matches_SameKey_IsTrue() =>
        AccessKey.Matches("secret-key", "secret-key").ShouldBeTrue();

    [Theory]
    [InlineData("Secret-key")]
    [InlineData("secret-key ")]
    [InlineData("secret")]
    [InlineData("secret-key-longer")]
    [InlineData("")]
    public void Matches_OtherKey_IsFalse(string provided) =>
        AccessKey.Matches("secret-key", provided).ShouldBeFalse();

    [Fact]
    public void Matches_NonAsciiKey_ComparesUtf8() =>
        AccessKey.Matches("ключ-é", "ключ-é").ShouldBeTrue();

    [Fact]
    public void Fingerprint_Key_IsFirst16HexOfSha256()
    {
        // SHA-256("abc") = ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad
        AccessKey.Fingerprint("abc").ShouldBe("ba7816bf8f01cfea");
    }

    [Fact]
    public void Fingerprint_Length_IsFingerprintLength() =>
        AccessKey.Fingerprint("anything").Length.ShouldBe(AccessKey.FingerprintLength);

    [Fact]
    public void Fingerprint_DoesNotContainKey() =>
        AccessKey.Fingerprint("secret-key").ShouldNotContain("secret");

    [Fact]
    public void Fingerprint_DifferentKeys_Differ() =>
        AccessKey.Fingerprint("key-one").ShouldNotBe(AccessKey.Fingerprint("key-two"));

    [Fact]
    public void FingerprintMatches_OwnFingerprint_IsTrue() =>
        AccessKey.FingerprintMatches("secret-key", AccessKey.Fingerprint("secret-key")).ShouldBeTrue();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("BA7816BF8F01CFEA")]
    [InlineData("ba7816bf8f01cfe")]
    [InlineData("ba7816bf8f01cfea0")]
    public void FingerprintMatches_OtherValue_IsFalse(string? fingerprint) =>
        AccessKey.FingerprintMatches("abc", fingerprint).ShouldBeFalse();

    [Fact]
    public void FingerprintMatches_RotatedKey_IsFalse() =>
        AccessKey.FingerprintMatches("new-key", AccessKey.Fingerprint("old-key")).ShouldBeFalse();

    private static IConfiguration Config(string? key) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [AccessKey.SettingName] = key })
            .Build();
}
