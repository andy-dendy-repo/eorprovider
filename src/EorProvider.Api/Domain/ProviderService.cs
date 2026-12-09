namespace EorProvider.Api.Domain;

/// <summary>A service the provider offers. One row per provider and service.</summary>
public sealed class ProviderService
{
    public int ProviderId { get; set; }
    public Provider? Provider { get; set; }
    public int ServiceId { get; set; }
    public Service? Service { get; set; }
}
