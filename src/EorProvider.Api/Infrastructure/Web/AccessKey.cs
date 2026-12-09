using System.Security.Cryptography;
using System.Text;

namespace EorProvider.Api.Infrastructure.Web;

/// <summary>
/// The shared access key (config <c>Import:ApiKey</c>) that opens the import endpoint and the admin login. Comparisons are
/// constant time.
/// </summary>
public static class AccessKey
{
    /// <summary>Configuration key that holds the access key.</summary>
    public const string SettingName = "Import:ApiKey";

    /// <summary>Length of <see cref="Fingerprint"/> in hex characters.</summary>
    public const int FingerprintLength = 16;

    /// <summary>The configured key, or null when it is missing or empty (import and admin login are then closed).</summary>
    public static string? Configured(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var key = configuration[SettingName];
        return string.IsNullOrEmpty(key) ? null : key;
    }

    /// <summary>Constant-time comparison. Hashing first gives equal-length inputs, so the key length does not leak.</summary>
    public static bool Matches(string expected, string provided)
    {
        ArgumentNullException.ThrowIfNull(expected);
        ArgumentNullException.ThrowIfNull(provided);
        return CryptographicOperations.FixedTimeEquals(
            SHA256.HashData(Encoding.UTF8.GetBytes(expected)),
            SHA256.HashData(Encoding.UTF8.GetBytes(provided)));
    }

    /// <summary>
    /// First <see cref="FingerprintLength"/> lowercase hex characters of the key's SHA-256. Stored in the admin cookie so that
    /// rotating the key invalidates every admin session.
    /// </summary>
    public static string Fingerprint(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(key)))[..FingerprintLength];
    }

    /// <summary>Whether <paramref name="fingerprint"/> is the <see cref="Fingerprint"/> of <paramref name="key"/> (constant time).</summary>
    public static bool FingerprintMatches(string key, string? fingerprint) =>
        fingerprint is not null && CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(Fingerprint(key)),
            Encoding.UTF8.GetBytes(fingerprint));
}
