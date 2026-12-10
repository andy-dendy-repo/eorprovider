using System.ComponentModel;

namespace EorProvider.Api.Features.Admin.ProviderServices;

/// <summary>Body of <c>PUT /api/admin/providers/{id}/services</c> and the Services tab form (<c>Input.Services</c>, one per checkbox).</summary>
public sealed record ServicesInput
{
    [Description("Service slugs, e.g. [\"employer-of-record\", \"global-payroll\"] (old names such as GlobalPayroll or eor are accepted). Replaces the provider's services; [] removes all.")]
    public List<string>? Services { get; set; }
}

/// <summary>A provider's services.</summary>
/// <param name="Services">Service slugs in display order.</param>
public sealed record ProviderServiceList(int ProviderId, IReadOnlyList<string> Services);

/// <summary>One service checkbox: the slug is the posted value.</summary>
public sealed record ServiceChoice(string Slug, string Name);
