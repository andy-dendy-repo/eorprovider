using System.Text.RegularExpressions;

namespace EorProvider.Api.Infrastructure.Web;

/// <summary>
/// Google Analytics (GA4) measurement ID from config <c>Analytics:GaMeasurementId</c>. Analytics is off when the value is
/// missing or not a valid ID.
/// </summary>
public sealed partial class AnalyticsSettings
{
    public AnalyticsSettings(string? measurementId)
    {
        var trimmed = measurementId?.Trim();
        MeasurementId = trimmed is not null && MeasurementIdPattern().IsMatch(trimmed) ? trimmed : null;
    }

    /// <summary>Validated GA4 measurement ID, e.g. <c>G-ABC123XYZ</c>; null when analytics is off.</summary>
    public string? MeasurementId { get; }

    /// <summary>True when a valid measurement ID is configured.</summary>
    public bool Enabled => MeasurementId is not null;

    [GeneratedRegex("^G-[A-Z0-9]{4,20}$", RegexOptions.CultureInvariant)]
    private static partial Regex MeasurementIdPattern();
}
